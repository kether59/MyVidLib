# Technical media analysis (M1.5)

M1.5 analyzes indexed video files with FFprobe without changing the physical file or
creating or associating a catalog work.

## FFprobe resolution

- Production uses only the bundled executable at `Tools/ffprobe/<platform>/ffprobe`.
- Development and tests may set `MYVIDLIB_FFPROBE_PATH` to an explicit executable.
- The executable is never resolved from `PATH` automatically.
- The expected Windows x64 artifact is `Tools/ffprobe/win-x64/ffprobe.exe`.
- The Linux ARM64 layout is reserved at `Tools/ffprobe/linux-arm64/ffprobe`.

No FFprobe binary is bundled until provenance, licensing, redistribution obligations,
and notices are verified. The environment variable and bundled layout prepare packaging
without introducing an unverified executable.

## Process and persistence

- FFprobe runs with redirected output, no shell, argument lists, a 3-minute timeout,
  cancellation, and process-tree termination.
- Two analyses run concurrently and two additional requests may wait.
- One analysis may run per `MediaFileId`.
- Successful results replace the previous successful technical snapshot atomically.
- Failed attempts are stored separately and never remove the last successful snapshot.
- `MediaFile.DurationMs` is the single persisted physical duration.

## Reanalysis

A file is reanalyzed manually or when it has no successful analysis, size or modification
time changed, or a later FFprobe version must be adopted. Permanent unsupported-format
and unavailable states avoid automatic loops.
