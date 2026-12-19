import unittest

from ai_backend.extractive_assistant import extract_answer
from ai_backend.rag_service import KnowledgeBase


class ExtractiveTests(unittest.TestCase):
    def test_attribution_and_language(self):
        kb = KnowledgeBase("knowledge/cgwb_groundwater.jsonl")
        question = "المياه الجوفية الاستخراج"
        answer = extract_answer(question, kb.retrieve(question))
        self.assertIsNotNone(answer)
        self.assertIn("[CGWB-", answer)

    def test_no_evidence(self):
        self.assertIsNone(extract_answer("groundwater", []))
        self.assertIsNone(extract_answer("what is", []))
