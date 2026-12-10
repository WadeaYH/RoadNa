"""X-Api-Key check. The key is the shared secret between the .NET server and this service."""
import secrets

from fastapi import Header, HTTPException, Request


def require_api_key(request: Request, x_api_key: str | None = Header(default=None)) -> None:
    expected = request.app.state.settings.api_key
    if not expected:
        return   # no key configured: local development only (a warning is logged at start-up)
    if not x_api_key or not secrets.compare_digest(x_api_key, expected):
        raise HTTPException(status_code=401, detail="Missing or wrong X-Api-Key.")
