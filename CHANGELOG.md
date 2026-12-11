# Changelog — NHKService

## [1.1.0] - 2026-12-11
### Added
- `CsvImportProcessor`: RFC-4180 CSV parser (`ParseCsvLine`), header & row format validation (`ValidateAndParseLines`), and batch duplicate `barcode` detection (`FindDuplicateBarcodesInDb`).
- `Error_Path` setting in `App.config` (`db._ERROR_PATH`) with Impersonation support and safe file move (`MoveFileSafely`) with collision timestamping.
- File lock check (`IsFileLocked`) to skip files still being written.
- Database import logging script (`Database/01_Create_Import_Log_Tables.sql`) for `[Import_Log]` and `[Import_Error_Detail]` (1:N relation) and `SaveImportLogToDb()`.
- Version logging at startup (`Starting NHKService v1.1.0.`).

### Fixed
- Fixed cross-file `ref RET` state bug where a failed CSV could be moved to `Imported` and deleted after a preceding successful file.
- Prevented failed/duplicate CSV files from remaining stuck in `Souce_Path` and looping infinitely (transient SQL errors still retry; format/PK errors roll back and move to `Error`).
- Clean service shutdown via `ManualResetEvent` in `OnStop()` and automatic log folder creation.

## [1.0.0] - 2020
- Initial Windows Service release (`836a4ba`).
