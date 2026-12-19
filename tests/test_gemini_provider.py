import io
import json
import unittest
from unittest.mock import patch

from ai_backend.llm_provider import GeminiProvider, LLMUnavailable


class GeminiTests(unittest.TestCase):
    def test_generation_request(self):
        evidence = [{"id": "S1", "title": "Water", "publisher": "Test",
                     "published": "2025", "text": "Water below ground.", "source_url": "https://example.org"}]
        response = io.BytesIO(json.dumps({"candidates": [{"content": {"parts": [
            {"text": "Groundwater [S1]"}]}}]}).encode())
        with patch("urllib.request.urlopen", return_value=response) as call:
            result = GeminiProvider("test-key", "gemini-2.5-flash").answer("What is groundwater?", evidence)
        self.assertEqual(result, "Groundwater [S1]")
        request = call.call_args.args[0]
        self.assertIn(":generateContent", request.full_url)
        self.assertNotIn("test-key", request.full_url)

    def test_missing_key(self):
        with patch.dict("os.environ", {}, clear=True):
            self.assertFalse(GeminiProvider().enabled)
            with self.assertRaises(LLMUnavailable):
                GeminiProvider().answer("Question", [])
