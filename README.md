# Handy Paper Forces BETA 10.52.11

Invoices, estimates, work orders, calendar, clients, time clock, payroll, mileage, job profit and accountant reports for Handy Force LLC.

## Build (Windows)
Extract to a new folder, then run `npm install` and `npm run package:win`. Output is in `release/`.

## Shipping an auto-updating release
The app checks GitHub Releases on this repo (DaDuck87/Handy-Paper-Forces) for updates, but **only the NSIS-installed version can self-update** — the portable .exe can't. To publish a version that installed copies will pick up automatically:
1. Bump `version` in `package.json` (and the title in this README) first — electron-updater matches by version number.
2. Create a GitHub Personal Access Token with the `repo` scope (classic token) or `contents: write` (fine-grained), and set it as an environment variable: `set GH_TOKEN=...` (Windows cmd) or `$env:GH_TOKEN="..."` (PowerShell).
3. Run `npm run release:win`. This builds the NSIS installer and uploads it, plus a `latest.yml`, as a new GitHub Release — automatically, no need to use the GitHub website.
4. Anyone with the NSIS-installed app will be offered the update automatically the next time they open it (checked a few seconds after launch, and from Settings → Data storage → "Check for updates").
This has to be run from a real Windows machine (or anywhere with `wine` installed) — NSIS packaging needs `wine` on Linux/Mac, which isn't available in every environment.

## Notes
- Data lives in `handy-paper-forces-data.json` (change the folder in Settings). Daily backups are kept in a `backups` folder (also changeable in Settings).
- Sign-in protects the app but the data file itself is not encrypted.
- Tax figures (set-aside, 1099 threshold, mileage rate) are planning aids. Confirm them with your accountant.
