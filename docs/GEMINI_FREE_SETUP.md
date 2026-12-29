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
dotnet run --project backend/src/HydroPinn.Api
```

Open Data in Flutter and ask the assistant. The default model is
`gemini-2.5-flash`. Override with `HYDROPINN_GEMINI_MODEL` if needed.
The key is used only by the backend. Never paste it into Flutter or commit it.
Each teammate can create their own free-tier key. The repository includes
`.env.example` as a template. Copy it to `.env` locally and fill in the key.
The backend reads environment variables, so load the local file in PowerShell
before starting it if using this template

```powershell
Copy-Item .env.example .env
# Edit .env locally, then load its entries into this terminal
Get-Content .env | Where-Object { $_ -match '^[A-Z_]+=.+' } | ForEach-Object {
    $name, $value = $_ -split '=', 2
    [Environment]::SetEnvironmentVariable($name, $value, 'Process')
}
dotnet run --project backend/src/HydroPinn.Api
```

Run `Copy-Item` only when creating the file. Each teammate should keep their
own key private. If a key was shared publicly, revoke it and create a new one.
Without a key the assistant returns attributed excerpts. Provider failures
return an error and do not silently fabricate a generated answer.

Pollinations Classic is an optional experimental free provider enabled by
`HYDROPINN_FREE_LLM=pollinations`. Its public endpoint failed with an invalid
model error during testing, so it is disabled by default.
