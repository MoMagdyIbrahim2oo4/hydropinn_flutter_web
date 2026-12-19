import io
import json
import unittest
from unittest.mock import patch

from ai_backend.llm_provider import GrokResponsesProvider, LLMUnavailable


class GrokTests(unittest.TestCase):
    def test_request_and_response(self):
        evidence = [{"id": "S1", "title": "Test", "publisher": "Test",
                     "published": "2025", "text": "Evidence", "source_url": "https://example.org"}]
        response = io.BytesIO(json.dumps({"output": [{"type": "message", "content": [
            {"type": "output_text", "text": "Answer [S1]"}]}]}).encode())
        with patch("urllib.request.urlopen", return_value=response) as call:
            answer = GrokResponsesProvider("test-key", "test-model").answer("Question", evidence)
        self.assertEqual(answer, "Answer [S1]")
        request = call.call_args.args[0]
        self.assertEqual(request.full_url, "https://api.x.ai/v1/responses")
        self.assertEqual(json.loads(request.data)["model"], "test-model")

    def test_no_evidence(self):
        with self.assertRaises(LLMUnavailable):
            GrokResponsesProvider("test-key").answer("Question", [])
