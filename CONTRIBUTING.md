# Contributing to EgxSharp

Thanks for helping. EgxSharp is a 0.x preview, so APIs can still change; small, focused pull requests are easiest to review.

## Before you start

- Look at the open issues and [docs/good-first-issues.md](docs/good-first-issues.md). Comment on an issue before you start larger work, so two people don't build the same thing.
- **Never commit real market data**, API keys or tokens. Tests and samples use the synthetic data in `samples/data` or data made inside the test.
- New data sources need a link to the source's terms of use that allow the access the adapter makes. Adapters are opt-in and take the user's own key.

## Build and test

```bash
dotnet build EgxSharp.slnx
dotnet test EgxSharp.slnx
```

Needs the .NET 10 SDK. Everything runs offline.

## Pull requests

1. Branch from `main`.
2. Keep the change to one topic. Add or update tests for every behaviour change.
3. `dotnet build` must show 0 warnings (the library treats warnings as errors).
4. Update the docs in `docs/` when you change behaviour or add an option.
5. Describe what changes for a user of the library in the PR description.

## Code style

- C# with nullable reference types on, file-scoped namespaces, `DateOnly` for trading days, `decimal` for prices.
- Public types and members get XML doc comments when the name alone does not say what they do.
- No new dependency in the library without a reason in the PR.

## Reporting bugs

Use the bug report template. Include the smallest data that shows the problem, made up if possible, and never paste a key or token.
