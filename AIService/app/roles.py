"""Who may use the chat, and which documents each role may read."""

STAFF_ROLES = ("reviewer", "team_member", "team_leader", "supervisor", "manager", "admin")


def normalize_role(role: str) -> str:
    return role.strip().lower().replace("-", "_").replace(" ", "_")


def is_staff(role: str) -> bool:
    return normalize_role(role) in STAFF_ROLES
