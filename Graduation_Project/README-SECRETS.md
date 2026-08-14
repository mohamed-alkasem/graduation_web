# Secrets configuration

`appsettings.json` contains **no secrets**. `AzureOpenAI:ApiKey` and `Jwt:SecretKey` are
empty strings there and must be supplied from outside the repository.

- **Local development** → .NET User Secrets
- **Deployment** → environment variables

`Program.cs` reads both, layered after `appsettings*.json` so they override it:

```csharp
builder.Configuration.AddUserSecrets<Program>(optional: true);
builder.Configuration.AddEnvironmentVariables();
```

The application **fails at startup** if either secret is missing — it will not fall back to a
default or run in a degraded mode. `Jwt:SecretKey` is validated in `Program.cs`;
`AzureOpenAI:Endpoint`, `ApiKey` and `DeploymentName` are validated in the
`AiEvaluationService` constructor.

---

## Local setup

Run these from the project directory (`Graduation_Project/`, the one containing
`Graduation_Project.csproj`).

The `UserSecretsId` is already set in the `.csproj`, so `init` is only needed once per clone
and is harmless to repeat:

```bash
dotnet user-secrets init
```

Then set both secrets, substituting your own values:

```bash
dotnet user-secrets set "AzureOpenAI:ApiKey" "<your-azure-openai-key>"
dotnet user-secrets set "Jwt:SecretKey" "<a-long-random-string-at-least-32-chars>"
```

Verify:

```bash
dotnet user-secrets list
```

Expected output:

```
Jwt:SecretKey = <a-long-random-string-at-least-32-chars>
AzureOpenAI:ApiKey = <your-azure-openai-key>
```

To remove one, or to clear everything:

```bash
dotnet user-secrets remove "AzureOpenAI:ApiKey"
dotnet user-secrets clear
```

### Generating a JWT signing key

The key is used with HMAC-SHA256, so it must be at least 32 bytes. Any of these work:

```bash
# PowerShell
[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Max 256 }))

# Bash / Git Bash
openssl rand -base64 48
```

### Where the secrets are stored

User Secrets are stored **outside** the repository, in plain text, per user:

- Windows: `%APPDATA%\Microsoft\UserSecrets\graduation-project-kariyer-koprusu\secrets.json`
- Linux/macOS: `~/.microsoft/usersecrets/graduation-project-kariyer-koprusu/secrets.json`

They are a development convenience, not an encrypted store. Do not use them in production.

---

## Deployment

Set environment variables. .NET maps `__` (double underscore) to the `:` configuration
separator, so nested keys become:

| Configuration key | Environment variable |
|---|---|
| `AzureOpenAI:ApiKey` | `AzureOpenAI__ApiKey` |
| `Jwt:SecretKey` | `Jwt__SecretKey` |

```bash
# Linux / container
export AzureOpenAI__ApiKey="<your-azure-openai-key>"
export Jwt__SecretKey="<your-jwt-signing-key>"
```

```powershell
# Windows, current session
$env:AzureOpenAI__ApiKey = "<your-azure-openai-key>"
$env:Jwt__SecretKey = "<your-jwt-signing-key>"
```

For Azure App Service these go in **Configuration → Application settings**. For containers,
pass them with `-e` or via the orchestrator's secret store; do not bake them into the image.

Any other setting can be overridden the same way — for example
`AzureOpenAI__Temperature=0.0` or `ConnectionStrings__DefaultConnection=...`.

---

## Rotating a key

1. Create the new key in the Azure portal (**Azure OpenAI resource → Keys and Endpoint**;
   rotate one of the two keys so the other keeps serving traffic).
2. Update the value in User Secrets and in every deployment environment.
3. Restart the application.
4. Revoke the old key in the portal.

For `Jwt:SecretKey`, changing the value invalidates every token already issued — all users
are signed out of the API and must log in again. There is no key-ring or overlap window in
the current implementation.

---

## Notes

- Never commit a real key. `appsettings.json` is tracked, so anything written into it is
  published; `appsettings.Development.json`, `appsettings.Local.json`, `.env` and `*.user`
  are ignored by `.gitignore`.
- The key previously present in `appsettings.json` has been rotated and is dead. It was
  never committed to git history (`.gitignore` excluded the file), so no history rewrite was
  required — but it may exist in archives of the project folder such as a `.zip` or `.rar`
  export, which `.gitignore` does not protect against.
