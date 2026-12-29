# Publishing YtMp4 on winget

Only submit once the release zip is **signed and no longer flagged** by Defender
(winget-pkgs validation scans every installer and rejects flagged ones).

1. Cut a release (the Release workflow uploads `ytmp4.zip`).
2. On Windows: `winget install wingetcreate`
3. First submission (uses the templates in this folder):
   ```powershell
   wingetcreate new https://github.com/sacor10/ytmp4/releases/download/vX.Y/ytmp4.zip
   ```
   or edit these manifests (version, URL, `Get-FileHash ytmp4.zip`), check with
   `winget validate winget\` and `winget install --manifest winget\`, then open a PR to
   https://github.com/microsoft/winget-pkgs under `manifests/s/sacor10/ytmp4/<version>/`.
4. Later releases:
   ```powershell
   wingetcreate update sacor10.ytmp4 --version X.Y --urls <zip-url> --submit
   ```
   This needs a GitHub token (`--token` or `WINGET_CREATE_GITHUB_TOKEN`).
Users then run `winget install sacor10.ytmp4`.
