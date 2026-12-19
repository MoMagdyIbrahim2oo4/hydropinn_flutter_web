"""Offline source excerpts. No model, network, or generated scientific claims."""
import re

from .rag_service import STOP_WORDS, TOKEN


def extract_answer(question, evidence):
    terms = {t for t in TOKEN.findall(question.casefold()) if t not in STOP_WORDS}
    if not terms:
        return None
    passages = []
    for doc in evidence:
        # Preserve the original wording and attribution. Prefer the query language.
        for text in re.split(r"(?<=[.!؟])\s+|\n+", doc["text"]):
            tokens = set(TOKEN.findall(text.casefold())) - STOP_WORDS
            overlap = terms & tokens
            if overlap:
                arabic_query = bool(re.search(r"[\u0600-\u06ff]", question))
                arabic_text = bool(re.search(r"[\u0600-\u06ff]", text))
                passages.append((arabic_query == arabic_text, len(overlap), doc["score"], text, doc["id"]))
    if not passages:
        return None
    passages.sort(key=lambda p: (p[0], p[1], p[2]), reverse=True)
    selected = []
    seen = set()
    for language_match, _, _, text, source_id in passages:
        if not language_match or source_id in seen:
            continue
        selected.append(f"{text} [{source_id}]")
        seen.add(source_id)
        if len(selected) == 2:
            break
    return "\n\n".join(selected) or None
