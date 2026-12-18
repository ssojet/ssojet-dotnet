# Releasing

Releases of `SSOJet` and `SSOJet.AspNetCore` are published to
[NuGet.org](https://www.nuget.org/packages/SSOJet) by
`.github/workflows/release.yml` when a `v*` tag is pushed. Publishing uses
NuGet trusted publishing (OIDC): the workflow exchanges a GitHub token for a
short-lived NuGet API key. No API key is stored anywhere.

## One-time setup

1. **GitHub environment.** In this repository: Settings, Environments, New
   environment, name `nuget`. Optionally add required reviewers and limit it
   to tags matching `v*`.
2. **Repository variable.** Under Settings, Secrets and variables, Actions,
   Variables, add `NUGET_USER`: the NuGet.org profile name (not the email)
   of the account that owns the packages. It is a user name, not a credential.
3. **NuGet trusted publishing policy.** Signed in to NuGet.org as that
   account, open the account menu, Trusted Publishing, "Add" and enter:

   | Field | Value |
   |---|---|
   | Policy name | `ssojet-dotnet` (any name) |
   | Package owner | the account (or organization) that will own `SSOJet` and `SSOJet.AspNetCore` |
   | Repository owner | `ssojet` |
   | Repository | `ssojet-dotnet` |
   | Workflow file | `release.yml` |
   | Environment | `nuget` |

## Releasing a version

1. Set `<VersionPrefix>` in `Directory.Build.props` and update `CHANGELOG.md`,
   in a pull request. Merge it to `main`.
2. Tag the merged commit on `main` and push the tag:

   ```sh
   git checkout main && git pull
   git tag v0.1.0 && git push origin v0.1.0
   ```

The workflow fails without publishing if the tag (minus the `v`) differs from
`VersionPrefix`, or if the build or tests fail. Pushing uses `--skip-duplicate`,
so re-running a release that partly succeeded is safe.
