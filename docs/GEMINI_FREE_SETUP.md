# Free Gemini generation

Create a key at https://aistudio.google.com/apikey using a project on the
Gemini API free tier. Free availability, model quotas and regional eligibility
are controlled by Google. Do not enable paid billing if you require zero cost.
Free tier prompts may be used to improve Google products. The assistant sends
the question and retrieved source summaries to Google.

From the project root in PowerShell:

```powershell
$secret = Read-Host "Gemini API key" -AsSecureString
$env:GEMINI_API_KEY = [System.Net.NetworkCredential]::new("", $secret).Password
python -m ai_backend
```

Open Data in Flutter and ask the assistant. The default model is
`gemini-2.5-flash`. Override with `HYDROPINN_GEMINI_MODEL` if needed.
The key is used only by the backend. Never paste it into Flutter or commit it.
Without a key the assistant returns attributed excerpts. Provider failures
return an error and do not silently fabricate a generated answer.

Pollinations Classic is an optional experimental free provider enabled by
`HYDROPINN_FREE_LLM=pollinations`. Its public endpoint failed with an invalid
model error during testing, so it is disabled by default.
