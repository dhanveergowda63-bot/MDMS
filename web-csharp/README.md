# MDMS C# web app

Server-rendered frontend (`Mdms.Web/`). It talks to the backend only through the API: it references `backend/Mdms.Contracts`, never `Mdms.Data`.

- Logs in through `POST /api/v1/auth/login` and keeps the JWT server-side in an encrypted HttpOnly auth cookie.
- A typed `HttpClient` adds the token to every API call.
- The API address comes from configuration, not hard-coded.
