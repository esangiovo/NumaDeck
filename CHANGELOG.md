# Changelog

## 5.1.0

First version with files to download.

- Errors the program used to ignore are now written to the log file as `DETAIL`, once for each place, which makes problems easier to find.
- "No photo found" is remembered even if you change the language.
- Broken answers from GitHub or Wikimedia are refused instead of read halfway.
- Each release carries an attestation that proves it was built by GitHub from the public code.
- Large parts of the code were split into smaller functions, with more automated tests.

## 5.0.0

First public version. Before this it was a private tool called JogosCPU1.

- New name and new code structure, in English, with automated tests.
- Interface in English and Portuguese.
- Opening screen that shows each check while the program loads.
- Looks for new versions on GitHub and asks before updating.
- After a crash, offers to open a GitHub issue with a report free of personal data.
- Settings moved from `config.txt` to `settings.ini`.
