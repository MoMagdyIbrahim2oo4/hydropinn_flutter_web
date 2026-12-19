# LLM and RAG Implementation Report

## Implemented

- A curated corpus of four source-attributed CGWB notes: Chennai aquifer report, national groundwater resource compilation, piezometer monitoring guidance and high-frequency groundwater data guidance.
- Deterministic BM25 retrieval with stable source IDs, publisher, publication date and source URL.
- POST /api/v1/assistant/ask returns retrieved sources without generation when no key is configured; with a server-side key, it calls the OpenAI Responses API and supplies only retrieved evidence with instructions to abstain and cite.
- Flutter assistant entry in the existing Data & Export view includes loading, error, retrieval-only and source-display states.

The corpus contains concise summaries and links, not complete source documents. Retrieval can answer only from these summaries and is not a substitute for official publications.

## Provider setup and limitation

Set OPENAI_API_KEY in the backend process environment to enable generation. Select a permitted model using HYDROPINN_LLM_MODEL. No credential is stored in Flutter Web. No key was available during implementation, so live generation was not exercised. Without a key, retrieval works and the UI indicates that no generated answer is available.

## Safety and evaluation

Provider instructions require source-bounded answers and prohibit invented site recommendations, predictions and parameters. This is defense-in-depth, not a guarantee. Tests cover retrieval and missing credentials; production answer quality, multilingual factuality, refusal, prompt-injection resistance and retrieval recall still need domain-reviewed evaluation. RAG does not treat synthetic app metrics as factual groundwater knowledge.

A small golden retrieval check currently tests four query/source pairs (English) at top-1 and one irrelevant-query abstention, plus one Arabic Chennai query. It is a smoke evaluation over four documents, not a representative quality benchmark.
