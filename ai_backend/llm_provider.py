"""Optional OpenAI Responses API provider using only server-side environment secrets."""

from __future__ import annotations

import json
import os
import urllib.error
import urllib.request
from typing import Any


class LLMUnavailable(RuntimeError):
    pass


def evidence_prompt(evidence):
    return "\n\n".join(
        f"[{d['id']}] {d['title']} ({d['publisher']}, {d['published']})\n{d['text']}\nSource: {d['source_url']}"
        for d in evidence
    )


GROUNDING = (
    "Answer only using the supplied evidence. Distinguish source statements from inference. "
    "If evidence is insufficient, say so. Do not invent aquifer parameters, predictions, units "
    "or risk thresholds, or give site-specific pumping recommendations. "
    "Cite the supplied source IDs in square brackets. Answer in the user's language."
)


class PollinationsClassicProvider:
    """Free, rate-limited public generation. Explicit opt-in sends prompts externally."""

    enabled = True

    def answer(self, question, evidence):
        if not evidence:
            raise LLMUnavailable("No evidence available")
        payload = json.dumps({
            "model": "openai", "stream": False,
            "messages": [{"role": "system", "content": GROUNDING},
                         {"role": "user", "content": f"Evidence:\n{evidence_prompt(evidence)}\n\nQuestion: {question}"}],
        }).encode()
        request = urllib.request.Request(
            "https://text.pollinations.ai/openai", data=payload, method="POST",
            headers={"Content-Type": "application/json", "User-Agent": "HydroPINN/1.0"},
        )
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                data = json.loads(response.read())
            answer = data["choices"][0]["message"]["content"].strip()
        except (OSError, ValueError, KeyError, IndexError, TypeError, AttributeError) as exc:
            raise LLMUnavailable("Free generation service unavailable or rate limited") from exc
        if not answer:
            raise LLMUnavailable("Free generation service returned no text")
        return answer


class GeminiProvider:
    """Gemini Developer API with a server-side key."""

    def __init__(self, api_key=None, model=None):
        self.api_key = api_key or os.getenv("GEMINI_API_KEY")
        self.model = model or os.getenv("HYDROPINN_GEMINI_MODEL", "gemini-2.5-flash")

    @property
    def enabled(self):
        return bool(self.api_key)

    def answer(self, question, evidence):
        if not self.enabled or not evidence:
            raise LLMUnavailable("Gemini key or evidence unavailable")
        import re
        if not re.fullmatch(r"[a-zA-Z0-9._-]+", self.model):
            raise LLMUnavailable("Invalid Gemini model ID")
        payload = json.dumps({
            "system_instruction": {"parts": [{"text": GROUNDING}]},
            "contents": [{"role": "user", "parts": [
                {"text": f"Evidence:\n{evidence_prompt(evidence)}\n\nQuestion: {question}"}]}],
            "generationConfig": {"maxOutputTokens": 700},
        }).encode()
        request = urllib.request.Request(
            f"https://generativelanguage.googleapis.com/v1beta/models/{self.model}:generateContent",
            data=payload, method="POST",
            headers={"Content-Type": "application/json", "x-goog-api-key": self.api_key},
        )
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                body = json.loads(response.read())
            parts = body["candidates"][0]["content"]["parts"]
            answer = "\n".join(p["text"] for p in parts if "text" in p and not p.get("thought")).strip()
        except (OSError, ValueError, KeyError, IndexError, TypeError) as exc:
            raise LLMUnavailable("Gemini request failed") from exc
        if not answer:
            raise LLMUnavailable("Gemini returned no text")
        return answer


class LocalLlamaProvider:
    def __init__(self, url=None):
        self.url = (url or os.getenv("HYDROPINN_LOCAL_LLM_URL", "")).rstrip("/")

    @property
    def enabled(self):
        return bool(self.url)

    def answer(self, question, evidence):
        if not self.enabled or not evidence:
            raise LLMUnavailable("Local LLM or evidence unavailable")
        payload = json.dumps({
            "model": "hydropinn-local", "temperature": 0.1, "max_tokens": 500,
            "messages": [{"role": "system", "content": GROUNDING},
                         {"role": "user", "content": f"Evidence:\n{evidence_prompt(evidence)}\n\nQuestion: {question}"}],
        }).encode()
        request = urllib.request.Request(self.url + "/v1/chat/completions", data=payload,
                                         headers={"Content-Type": "application/json"}, method="POST")
        try:
            with urllib.request.urlopen(request, timeout=120) as response:
                data = json.loads(response.read())
            answer = data["choices"][0]["message"]["content"].strip()
        except (OSError, ValueError, KeyError, IndexError, TypeError) as exc:
            raise LLMUnavailable("Local LLM request failed") from exc
        if not answer:
            raise LLMUnavailable("Local LLM returned no text")
        return answer


class OpenAIResponsesProvider:
    def __init__(self, api_key: str | None = None, model: str | None = None):
        self.api_key = api_key or os.getenv("OPENAI_API_KEY")
        self.model = model or os.getenv("HYDROPINN_LLM_MODEL", "gpt-6-astra")

    @property
    def enabled(self) -> bool:
        return bool(self.api_key)

    def answer(self, question: str, evidence: list[dict[str, Any]]) -> str:
        if not self.api_key:
            raise LLMUnavailable("OPENAI_API_KEY is not configured")
        if not evidence:
            raise LLMUnavailable("No retrieved evidence; refusing an ungrounded answer")
        evidence_text = "\n\n".join(
            f"[{d['id']}] {d['title']} ({d['publisher']}, {d['published']})\n{d['text']}\nSource: {d['source_url']}"
            for d in evidence
        )
        payload = json.dumps({
            "model": self.model,
            "instructions": (
                "Answer only from the supplied evidence. Clearly distinguish source statements from inference. "
                "If evidence is insufficient, say so. Do not make site-specific pumping recommendations or invent "
                "aquifer parameters, predictions, units, or risk thresholds. Cite source IDs like [CGWB-CHENNAI-2017]."
            ),
            "input": f"Evidence:\n{evidence_text}\n\nQuestion: {question}",
            "max_output_tokens": 700,
        }).encode()
        request = urllib.request.Request(
            "https://api.openai.com/v1/responses", data=payload,
            headers={"Authorization": f"Bearer {self.api_key}", "Content-Type": "application/json"},
            method="POST",
        )
        try:
            with urllib.request.urlopen(request, timeout=45) as response:
                body = json.loads(response.read())
        except (urllib.error.URLError, TimeoutError, json.JSONDecodeError) as exc:
            raise LLMUnavailable("LLM provider request failed") from exc
        if body.get("error"):
            raise LLMUnavailable("LLM provider returned an error")
        texts = [part.get("text", "") for item in body.get("output", []) if item.get("type") == "message" for part in item.get("content", []) if part.get("type") == "output_text"]
        answer = "\n".join(t for t in texts if t).strip()
        if not answer:
            raise LLMUnavailable("LLM provider returned no text")
        return answer


class GrokResponsesProvider:
    """xAI Responses API. Credentials stay on the backend."""

    def __init__(self, api_key=None, model=None):
        self.api_key = api_key or os.getenv("XAI_API_KEY")
        self.model = model or os.getenv("HYDROPINN_XAI_MODEL", "grok-4.7")

    @property
    def enabled(self):
        return bool(self.api_key)

    def answer(self, question, evidence):
        if not self.enabled or not evidence:
            raise LLMUnavailable("Grok key or evidence unavailable")
        payload = json.dumps({
            "model": self.model, "instructions": GROUNDING,
            "input": f"Evidence:\n{evidence_prompt(evidence)}\n\nQuestion: {question}",
            "max_output_tokens": 700,
        }).encode()
        request = urllib.request.Request(
            "https://api.x.ai/v1/responses", data=payload,
            headers={"Authorization": f"Bearer {self.api_key}", "Content-Type": "application/json"},
            method="POST",
        )
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                body = json.loads(response.read())
            texts = [part.get("text", "") for item in body.get("output", [])
                     if item.get("type") == "message" for part in item.get("content", [])
                     if part.get("type") == "output_text"]
            answer = "\n".join(t for t in texts if t).strip()
        except (OSError, ValueError, TypeError, AttributeError) as exc:
            raise LLMUnavailable("Grok request failed") from exc
        if not answer:
            raise LLMUnavailable("Grok returned no text")
        return answer
