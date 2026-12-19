# Handy Paper Forces BETA 10.52.11

Invoices, estimates, work orders, calendar, clients, time clock, payroll, mileage, job profit and accountant reports for Handy Force LLC.

## Build (Windows)
Extract to a new folder, then run `npm install` and `npm run package:win`. Output is in `release/`.

## Notes
- Data lives in `handy-paper-forces-data.json` (change the folder in Settings). Daily backups are kept in a `backups` folder (also changeable in Settings).
- Sign-in protects the app but the data file itself is not encrypted.
- Tax figures (set-aside, 1099 threshold, mileage rate) are planning aids. Confirm them with your accountant.
