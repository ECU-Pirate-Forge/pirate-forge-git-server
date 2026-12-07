# API

The API is hosted by `PirateForgeGitServer.ApiService`. Authenticated requests
use the bearer token returned by `POST /api/auth/login`.

## Pending assignments

`GET /api/assignments/pending` returns all assignments for courses in which the
authenticated user is enrolled as a student, excluding assignments with a
recorded submission run for that student. Overdue assignments remain pending.
Results are not paginated; assignments with due dates sort first in ascending
order, followed by assignments without a due date.

Each item contains the assignment identifier, title, and optional due date:

```json
[
  {
    "id": "00000000-0000-0000-0000-000000000000",
    "title": "Project One",
    "dueAt": "2026-12-20T23:59:00+00:00"
  }
]
```
