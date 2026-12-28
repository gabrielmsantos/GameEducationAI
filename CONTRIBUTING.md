# Contributing

Thank you for helping improve GameEducationAI.

## Development setup

Requirements:

- .NET SDK 8
- Unity 2022.3 LTS
- Docker for container validation
- Node.js for packaging the UPM package

Run the backend checks:

```bash
dotnet restore GameEducationAI.sln
dotnet build GameEducationAI.sln --configuration Release --no-restore
dotnet test GameEducationAI.sln --configuration Release --no-build
```

Validate the Unity package manifest:

```bash
npm pack ./unity/Packages/com.gameeducationai.framework --dry-run
```

## Pull requests

- Keep changes focused and include tests for behavioral changes.
- Preserve the dependency direction documented in the HLA.
- Do not add game-specific behavior to the framework core.
- Do not commit API keys, student personal data, generated `Library` folders,
  or build outputs.
- Update the package changelog for user-facing changes.

By submitting a contribution, you agree that it is licensed under Apache-2.0.
