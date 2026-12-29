# HydroPINN AI System Architecture

## Current implemented shape

    Flutter Web (six existing routes)
      Risk & Decision → exact station lookup
      Data & Export → grounded knowledge assistant
        ↓ configurable JSON HTTP API
    ASP.NET Core minimal API (.NET 10, backend/src/HydroPinn.Api, loopback by default)
      Station service → external CSV, read-only, SHA-256 versioned
      RAG → curated CGWB source summaries + BM25 retrieval
      Optional LLM → Gemini / xAI / OpenAI Responses API / local / Pollinations, backend key only
      PINN API → fail-closed until validated model and adapter exist
      DataTool CLI → read-only data-quality and split reports

The station service has no ML or LLM dependency. Retrieval works without an API key and returns attributed summaries. Generation is optional. The synthetic Egypt-context dashboard remains separate from the supplied Chennai files.

The backend was ported from the original Python standard-library service to ASP.NET Core with the same JSON contract, environment variables and behavior. The HTTP API lives in `backend/src/HydroPinn.Api`; station lookup, RAG/BM25, LLM providers, PINN gates and the data pipeline are in `backend/src/HydroPinn.Core`; the CLI replaces `python -m ai_backend.analyze_data` with `dotnet run --project backend/src/HydroPinn.DataTool`. Automated tests moved from Python `unittest` to xUnit in `backend/tests/HydroPinn.Tests`.

## Model and data status

- The 5,991-row observation CSV remains external and read-only during analysis.
- Data reports retain all rows. Conflicting duplicate tuples remain unresolved for domain review.
- The generated split holds out exact coordinate pairs; it is not a geographic block split and does not rule out nearby-location leakage.
- No PINN artifact is available. Derivative scaling helpers are implemented and tested, but there is no trained model/runtime, verified physical metadata, or enabled inference.
- The 20-row decision matrix is source guidance, not a classifier target or independently reviewed operating policy.

## Security and trust boundaries

The API binds to 127.0.0.1 by default. Flutter sends no provider key. OPENAI_API_KEY is read only by the backend. CORS defaults to * for local preview without credentials; set HYDROPINN_CORS_ORIGIN to the exact deployed client origin before deployment. Authentication, TLS, rate limiting and public-host configuration remain deployment tasks; do not expose this service publicly as-is.

Knowledge summaries are evidence text, not guarantees. Prompt rules cannot ensure factuality; source display, retrieval evidence, abstention and human review remain necessary for consequential use.
