"""RoadNa AI service. Start it with:  uvicorn app.main:app --port 8000"""
import logging
from contextlib import asynccontextmanager

from fastapi import Depends, FastAPI, HTTPException

from .config import Settings, load_settings
from .llm import LlmProvider, make_provider
from .rag import DocumentStore, HashingEmbedder
from .roles import STAFF_ROLES, is_staff
from .schemas import AnalyzeReportReply, AnalyzeReportRequest, ChatRequest, SummarizeRequest, TextReply
from .security import require_api_key
from .services.chat import ChatService
from .services.report_analyzer import ReportAnalyzer
from .services.summarizer import Summarizer

log = logging.getLogger("roadna-ai")


def create_app(settings: Settings | None = None, llm: LlmProvider | None = None, store: DocumentStore | None = None) -> FastAPI:
    """Build the app. Tests pass their own settings, fake model and document store; production passes nothing."""
    settings = settings or load_settings()
    llm = llm or make_provider(settings)
    if store is None:
        store = DocumentStore(HashingEmbedder())
        store.load_folder(settings.data_dir)

    @asynccontextmanager
    async def lifespan(_: FastAPI):
        if not settings.api_key:
            log.warning("AI_SERVICE_API_KEY is empty: requests are NOT checked. Set it before this service is reachable by others.")
        log.info("AI service ready: provider=%s, passages=%d", llm.name, len(store))
        yield

    app = FastAPI(title="RoadNa AI service", version="1.0.0", lifespan=lifespan)
    app.state.settings = settings

    analyzer = ReportAnalyzer(llm, settings)
    summarizer = Summarizer(llm, settings)
    chat = ChatService(llm, store, settings)
    protected = [Depends(require_api_key)]

    @app.get("/health")
    async def health():
        return {"status": "ok", "provider": llm.name, "passages": len(store)}

    @app.post("/analyze-report", response_model=AnalyzeReportReply, response_model_by_alias=True, dependencies=protected)
    async def analyze_report(request: AnalyzeReportRequest):
        return await analyzer.analyze(request)

    @app.post("/summarize", response_model=TextReply, response_model_by_alias=True, dependencies=protected)
    async def summarize(request: SummarizeRequest):
        return await summarizer.summarize(request)

    @app.post("/chat", response_model=TextReply, response_model_by_alias=True, dependencies=protected)
    async def chat_endpoint(request: ChatRequest):
        # The role and the city come from the .NET server (the signed-in account), never from the browser.
        if not is_staff(request.role):
            raise HTTPException(status_code=403, detail=f"The chat is for staff roles only ({', '.join(STAFF_ROLES)}).")
        return await chat.answer(request)

    return app


logging.basicConfig(level=logging.INFO, format="%(asctime)s [%(levelname)s] %(name)s: %(message)s")
app = create_app()
