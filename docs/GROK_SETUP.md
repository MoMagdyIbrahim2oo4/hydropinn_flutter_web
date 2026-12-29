# Grok setup

Create an xAI API key in the [Grok console](https://console.x.ai/).
API access and billing depend on the account. In the backend PowerShell terminal
set the key privately using a secure prompt:

```powershell
$secret = Read-Host "Grok API key" -AsSecureString
$env:XAI_API_KEY = [System.Net.NetworkCredential]::new("", $secret).Password
$env:HYDROPINN_XAI_MODEL = "grok-4.7"
dotnet run --project backend/src/HydroPinn.Api
```

Set the model ID to one available to your account. The backend sends the question
and retrieved source summaries to xAI through its Responses API. The key stays
in the backend environment. Never commit it or put it in Flutter.
The assistant is available in the Data view. With no key configured it returns
retrieved sources without generating an answer. Live generation requires a
valid key and was not verified without one.
