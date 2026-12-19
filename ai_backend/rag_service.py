"""Small deterministic BM25 retriever over a curated, source-attributed corpus."""

from __future__ import annotations

import json
import math
import re
from pathlib import Path
from typing import Any

TOKEN = re.compile(r"[\w-]+", re.UNICODE)
STOP_WORDS = {
    "a", "an", "and", "are", "as", "at", "be", "by", "for", "from", "how",
    "in", "is", "it", "of", "on", "or", "the", "this", "to", "what", "when",
    "where", "which", "who", "why", "with", "من", "في", "عن", "على", "ما",
    "ماذا", "هل", "هذا", "هذه", "الى", "إلى", "و",
}


class KnowledgeBase:
    def __init__(self, path: str | Path | list[Path]):
        paths = path if isinstance(path, list) else [path]
        self.documents = [json.loads(line) for p in paths for line in Path(p).read_text(encoding="utf-8").splitlines() if line.strip()]
        if not self.documents:
            raise ValueError("Knowledge corpus is empty")
        ids = [d["id"] for d in self.documents]
        if len(ids) != len(set(ids)):
            raise ValueError("Knowledge document IDs must be unique")
        for doc in self.documents:
            if not all(doc.get(k) for k in ("id", "title", "source_url", "publisher", "text")):
                raise ValueError("Each knowledge document requires source attribution and text")
            doc["tokens"] = TOKEN.findall((doc["title"] + " " + doc["text"]).casefold())
        self.avgdl = sum(len(d["tokens"]) for d in self.documents) / len(self.documents)
        self.df: dict[str, int] = {}
        for doc in self.documents:
            for token in set(doc["tokens"]):
                self.df[token] = self.df.get(token, 0) + 1

    def retrieve(self, query: str, limit: int = 4) -> list[dict[str, Any]]:
        terms = [token for token in TOKEN.findall(query.casefold()) if token not in STOP_WORDS]
        if not terms:
            return []
        n = len(self.documents)
        scored = []
        for doc in self.documents:
            frequencies = {t: doc["tokens"].count(t) for t in set(terms)}
            score = 0.0
            for term in terms:
                tf = frequencies.get(term, 0)
                if not tf:
                    continue
                df = self.df.get(term, 0)
                idf = math.log(1 + (n - df + 0.5) / (df + 0.5))
                score += idf * tf * 2.2 / (tf + 1.2 * (0.25 + 0.75 * len(doc["tokens"]) / self.avgdl))
            if score > 0:
                scored.append((score, doc))
        scored.sort(key=lambda item: (-item[0], item[1]["id"]))
        return [{k: doc[k] for k in ("id", "title", "publisher", "source_url", "published", "text")} | {"score": round(score, 4)} for score, doc in scored[:max(1, min(limit, 8))]]
