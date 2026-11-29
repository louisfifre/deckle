# deploy-prod bug notes

## The summary lost every app of the suite once -App existed

- **Trigger:** any run of `deploy-prod.ps1` from v0.163.0, the version that added the `-App` parameter. Seen 2026-11-29 on the first deploy of the suite.
- **Observed symptom:** the five apps were built, self-checked and installed, but the summary listed none of them: no `Deckle Mail` line, nor any other app's.
- **Cause (established by reading the code and by a reproduction in pwsh):** the loop over the apps was named `$app`. PowerShell variable names ignore case, so `$app` was the `[string[]]$App` parameter, and each name assigned to it became a one-item array. The results were stored under that array as key, and the lookup by app name at the summary found nothing. Single-item arrays still compared equal to a name, which is why the builds themselves went through.
- **Violated invariant:** a script variable never reuses a parameter's name in another case. The comment above the loop in `deploy-prod.ps1` holds it.
- **Recurrence cue:** a deploy summary without the apps' lines, or an app reported under a name it does not have.

Regression: none in `deploy-prod.tests.ps1`. The app lines are only written after real Release builds and self-checks, which a script test does not run. The fix is checked by running `deploy-prod.ps1 -App mail` after the merge, which reaches the summary without building, since Mail is already at the commit.
