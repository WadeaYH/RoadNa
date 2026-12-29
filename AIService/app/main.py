"""RoadNa AI service. Start it with:  uvicorn app.main:app --port 8000"""
import asyncio
import logging
from contextlib import asynccontextmanager
from dataclasses import replace

from fastapi import Depends, FastAPI, HTTPException, Request
from pydantic import BaseModel, Field

from .config import Settings, load_settings
from .llm import LlmProvider, OllamaProvider, make_photo_fallback, make_provider
from .rag import DocumentBody, DocumentStore, ManagedDocument, ManagedDocuments, Reranker, RetrievalSettings, Retriever
from .rag.factory import build_embedder, build_reranker
from .roles import STAFF_ROLES, is_staff
from .schemas import AnalyzeReportReply, AnalyzeReportRequest, BriefingReply, BriefingRequest, ChatReply, ChatRequest, CheckNameReply, CheckNameRequest, CheckReportReply, CheckReportRequest, CheckThingReply, CheckThingRequest, FitAdReply, FitAdRequest, ForYouReply, ForYouRequest, JobLineReply, JobLineRequest, ReadVehicleReply, ReadVehicleRequest, SummarizeRequest, TextReply
from .security import require_api_key
from .services.briefing import BriefingWriter
from .services.chat import ChatService
from .services.fit_judge import FitJudge, JudgeFailed
from .services.for_you import ForYouWriter
from .services.job_liner import JobLiner, JobLineFailed
from .services.live_chat import LiveChat
from .services.name_checker import NameChecker, NameCheckFailed
from .services.report_analyzer import ReportAnalyzer
from .services.report_checker import ReportChecker
from .services.summarizer import Summarizer
from .services.thing_checker import CheckFailed, ThingChecker
from .services.vehicle_reader import VehicleReader

log = logging.getLogger("roadna-ai")


def create_app(settings: Settings | None = None, llm: LlmProvider | None = None, store: DocumentStore | None = None,
               reranker: Reranker | None = None, local_llm=None, photo_fallback=None) -> FastAPI:
    """Build the app. Tests pass their own settings, fake model, document store and reranker; production passes nothing.
    The embedding model and the reranker are loaded once here and shared by every request and every reload."""
    settings = settings or load_settings()
    llm = llm or make_provider(settings)
    # The daily analysis and the live answers of the chat read budgets and open problems, so they only ever go to the model on this computer.
    local_llm = local_llm or (llm if isinstance(llm, OllamaProvider) else make_provider(replace(settings, provider="ollama")))
    reranker = reranker or build_reranker(settings)
    managed_folder = settings.data_dir / "managed"
    if store is None:
        store = DocumentStore(build_embedder(settings))
        store.load_folder(settings.data_dir)
        managed = ManagedDocuments(store, managed_folder)
        managed.load()   # the documents the web app pushed earlier
    else:
        managed = ManagedDocuments(store, managed_folder)   # a store given by a test starts empty

    @asynccontextmanager
    async def lifespan(_: FastAPI):
        if not settings.api_key:
            log.warning("AI_SERVICE_API_KEY is empty: requests are NOT checked. Set it before this service is reachable by others.")
        log.info("AI service ready: provider=%s, embedder=%s, reranker=%s, passages=%d", llm.name, store.embedder.name, retriever.reranker_name, len(store))
        if isinstance(llm, OllamaProvider):
            llm.load_in_background()   # so the first report does not wait for the model to load
        yield

    app = FastAPI(title="RoadNa AI service", version="1.0.0", lifespan=lifespan)
    app.state.settings = settings

    analyzer = ReportAnalyzer(llm, settings)
    summarizer = Summarizer(llm, settings)
    briefings = BriefingWriter(local_llm, settings)
    for_you = ForYouWriter(local_llm, settings)
    things = ThingChecker(local_llm)
    reports = ReportChecker(local_llm, photo_fallback or make_photo_fallback(settings))
    fits = FitJudge(local_llm)
    names = NameChecker(local_llm)
    job_lines = JobLiner(local_llm)
    vehicles = VehicleReader(local_llm)
    retriever = Retriever(store, reranker, RetrievalSettings(top_k=settings.chat_top_k, candidates=settings.chat_candidates, rerank_floor=settings.rerank_min_score, per_document=settings.chat_per_document))
    chat = ChatService(llm, local_llm, retriever, settings, LiveChat(local_llm, settings))
    protected = [Depends(require_api_key)]

    @app.get("/health")
    async def health():
        return {"status": "ok", "provider": llm.name, "embedder": store.embedder.name, "reranker": retriever.reranker_name, "passages": len(store)}

    @app.post("/analyze-report", response_model=AnalyzeReportReply, response_model_by_alias=True, dependencies=protected)
    async def analyze_report(request: AnalyzeReportRequest):
        return await analyzer.analyze(request)

    @app.post("/summarize", response_model=TextReply, response_model_by_alias=True, dependencies=protected)
    async def summarize(request: SummarizeRequest):
        return await summarizer.summarize(request)

    @app.post("/briefing", response_model=BriefingReply, response_model_by_alias=True, dependencies=protected)
    async def briefing(request: BriefingRequest):
        return await briefings.write(request)

    @app.post("/for-you", response_model=ForYouReply, response_model_by_alias=True, dependencies=protected)
    async def for_you_sentences(request: ForYouRequest):
        return await for_you.write(request)

    @app.post("/check-thing", response_model=CheckThingReply, response_model_by_alias=True, dependencies=protected)
    async def check_thing(request: CheckThingRequest, http: Request):
        try:
            return await until_hung_up(things.check(request), http)
        except CheckFailed as ex:
            log.warning("check thing: %s", ex)
            raise HTTPException(status_code=503, detail="The check could not be made now.") from ex

    @app.post("/check-report", response_model=CheckReportReply, response_model_by_alias=True, dependencies=protected)
    async def check_report(request: CheckReportRequest, http: Request):
        try:
            return await until_hung_up(reports.check(request), http)
        except CheckFailed as ex:
            log.warning("check report: %s", ex)
            raise HTTPException(status_code=503, detail="The check could not be made now.") from ex

    @app.post("/read-vehicle", response_model=ReadVehicleReply, response_model_by_alias=True, dependencies=protected)
    async def read_vehicle(request: ReadVehicleRequest, http: Request):
        try:
            return await until_hung_up(vehicles.read(request), http)
        except CheckFailed as ex:
            log.warning("read vehicle: %s", ex)
            raise HTTPException(status_code=503, detail="No answer now.") from ex

    @app.post("/check-name", response_model=CheckNameReply, response_model_by_alias=True, dependencies=protected)
    async def check_name(request: CheckNameRequest, http: Request):
        try:
            return await until_hung_up(names.check(request), http)
        except NameCheckFailed as ex:
            log.warning("check name: %s", ex)
            raise HTTPException(status_code=503, detail="No answer now.") from ex

    @app.post("/job-line", response_model=JobLineReply, response_model_by_alias=True, dependencies=protected)
    async def job_line(request: JobLineRequest, http: Request):
        try:
            return await until_hung_up(job_lines.write(request), http)
        except JobLineFailed as ex:
            log.warning("job line: %s", ex)
            raise HTTPException(status_code=503, detail="No answer now.") from ex

    @app.post("/fit-ad", response_model=FitAdReply, response_model_by_alias=True, dependencies=protected)
    async def fit_ad(request: FitAdRequest):
        try:
            return await fits.judge(request)
        except JudgeFailed as ex:
            log.warning("fit ad: %s", ex)
            raise HTTPException(status_code=503, detail="No answer now.") from ex

    @app.post("/chat", response_model=ChatReply, response_model_by_alias=True, dependencies=protected)
    async def chat_endpoint(request: ChatRequest, http: Request):
        # The role and the city come from the .NET server (the signed-in account), never from the browser.
        if not is_staff(request.role):
            raise HTTPException(status_code=403, detail=f"The chat is for staff roles only ({', '.join(STAFF_ROLES)}).")
        return await until_hung_up(chat.answer(request), http)

    # ---------- documents the web app manages (key protected; the web database is the source of truth) ----------
    @app.get("/documents", dependencies=protected)
    def list_documents():
        return managed.held()

    @app.put("/documents/{document_id}", dependencies=protected)
    def put_document(document_id: int, body: DocumentBody):
        if document_id < 1:
            raise HTTPException(status_code=422, detail="The id must be 1 or more.")
        document = ManagedDocument(id=document_id, **body.model_dump())
        return {"id": document_id, "passages": managed.put(document)}

    @app.delete("/documents/{document_id}", dependencies=protected)
    def delete_document(document_id: int):
        if not managed.delete(document_id):
            raise HTTPException(status_code=404, detail="No such document.")
        return {"id": document_id}

    @app.post("/documents/sync", dependencies=protected)
    def sync_documents(body: SyncBody):
        try:
            count = managed.replace_all(body.documents)
        except ValueError as error:
            raise HTTPException(status_code=422, detail=str(error)) from error
        return {"documents": count, "passages": len(store)}

    @app.post("/documents/reload", dependencies=protected)
    def reload_documents():
        """Reads the hand-made files in data/ and the saved managed copies again, without a restart."""
        fresh = DocumentStore(store.embedder)   # same model, and the vector cache makes unchanged passages instant
        fresh.load_folder(settings.data_dir)
        reloaded = ManagedDocuments(fresh, managed_folder)
        reloaded.load()
        store.adopt(fresh)
        managed.adopt(reloaded)
        return {"passages": len(store), "managedDocuments": len(managed)}

    return app


async def until_hung_up(answer, http: Request):
    """The person pressed Stop: the web app hangs up, and the model stops too instead of finishing for nobody."""
    work = asyncio.create_task(answer)
    while not (await asyncio.wait({work}, timeout=0.4))[0]:
        if await http.is_disconnected():
            work.cancel()
            raise HTTPException(status_code=499, detail="The question was stopped.")
    return work.result()


class SyncBody(BaseModel):
    documents: list[ManagedDocument] = Field(default_factory=list, max_length=2000)


logging.basicConfig(level=logging.INFO, format="%(asctime)s [%(levelname)s] %(name)s: %(message)s")
app = create_app()
