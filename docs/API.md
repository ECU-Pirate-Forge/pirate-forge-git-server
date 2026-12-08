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

## Calendar assignments

`GET /api/assignments/calendar` returns every assignment with a due date from
courses in which the authenticated student is enrolled, the authenticated
instructor is assigned as an instructor, or the authenticated administrator has
any course membership. Completed assignments are included; assignments without
a due date are excluded. Results are not paginated and sort by due date, course
code, and assignment title. Only students, instructors, and administrators can
access this endpoint.

`dueDate` is the calendar date shown by the assignment's configured due date
and time. The API does not convert it to the server's or client's local
timezone.

```json
[
  {
    "id": "00000000-0000-0000-0000-000000000000",
    "title": "Project One",
    "courseCode": "CS101",
    "courseName": "Introduction to Computer Science",
    "dueDate": "2026-12-20"
  }
]
```
