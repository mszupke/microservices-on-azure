# Microservices on Azure

Learning the [microservices.io patterns](https://microservices.io/patterns/index.html) hands-on with .NET, Azure Container Apps and AKS: one shop, started as a monolith and pulled apart pattern by pattern. Recorded as it happens, as the basis for a course.

- [PLAN.md](PLAN.md): modules, patterns and the Azure services each one uses
- [sessions/](sessions/): one journal per session (predictions, what broke, questions)

## Contributing safely
This repo is public and has no secrets by design (see PLAN.md, "Public repo"). After cloning, turn on the secret-scanning hook:

```bash
brew install gitleaks
git config core.hooksPath .githooks
```
