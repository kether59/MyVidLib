# Technical media analysis (M1.5)

M1.5 analyzes indexed video files with FFprobe without changing the physical file or
creating or associating a catalog work.

## Implemented behavior

- Infrastructure resolves and validates the executable, invokes it without a shell,
  parses its JSON output, and coordinates analysis requests.
- The process runner uses argument lists, asynchronously drains both output streams,
  enforces a configurable timeout (3 minutes by default), and waits for process-tree
  termination on cancellation or timeout.
- At most two FFprobe processes run at once; at most two further requests are admitted.
  Duplicate requests for a `MediaFileId` and requests beyond capacity are rejected.
- Container information and duration, all supported video/audio/subtitle streams,
  language, title, disposition, and available HDR metadata are retained. The parser
  does not select a cover image as the main video stream or guess between ambiguous
  video candidates.
- A successful technical snapshot and its streams are replaced transactionally.
  Attempt status is persisted separately, so a failed attempt preserves the previous
  successful result and `MediaFile.DurationMs`.
- Analysis can be retried after a missing result, a file size or modification-time
  change, an FFprobe version change, an elapsed retry delay, or a manual request.
  Interrupted attempts are made retryable at startup without automatically starting
  a batch of analyses.
- Unsupported-format results are excluded from automatic retry; temporary failures
  observe a backoff, while manual reanalysis remains available.

## FFprobe resolution

- The executable path can be selected and tested in the Technical Media Analysis
  window. The configured path is stored in
  `%LOCALAPPDATA%\MyVidLib\ffprobe-path.txt`; no FFprobe binary is copied or
  downloaded by the application.
- Resolution order is: the persisted explicit path, an existing bundled executable
  at `Tools/ffprobe/<platform>/ffprobe`, then `MYVIDLIB_FFPROBE_PATH` in Development
  or Test only.
- The executable is never resolved from `PATH` automatically.
- The expected Windows x64 artifact is `Tools/ffprobe/win-x64/ffprobe.exe`.
- The Linux ARM64 layout is reserved at `Tools/ffprobe/linux-arm64/ffprobe`.
- Availability diagnostics distinguish missing configuration, a missing file,
  launch failure, invalid version output, incompatible architecture, and success.
- Saving or checking the executable never starts media analyses. Users explicitly
  start eligible analyses or reanalyze a selected file. Existing failed attempts and
  successful analysis snapshots are preserved.

No FFprobe binary is bundled until provenance, licensing, redistribution obligations,
and notices are verified. The environment variable and bundled layout prepare packaging
without introducing an unverified executable.

### Distribution and licensing status

The upstream FFmpeg 9.1 source release is the version currently considered. The
[official FFmpeg download page](https://ffmpeg.org/download.html) points to identifiable
third-party Windows build providers, including Gyan and BtbN; neither provider's
specific Windows x64 artifact has been selected or audited for this application.
FFmpeg's [legal page](https://ffmpeg.org/legal.html) explains that licensing depends
on the build configuration (LGPL or GPL). Therefore no binary version, build
configuration, checksum, redistribution permission, or required notices are claimed
as verified. Before packaging, select an exact provider artifact, inspect its build
configuration and license/notices, verify redistribution terms and checksums, and
include the required notices. Do not copy a system-installed executable into a release.

## Persistence and migration

The `MediaFile.DurationMs` property remains the single persisted physical duration.
The M1.5 stream migration consolidates the video-specific bitrate column into the
shared `MediaStreams.BitRate` column while copying existing values before dropping
the redundant column. No `MediaWork` relationship is introduced.

## Validation boundary

The test suite uses a fake FFprobe process and SQLite fixtures; unit tests do not
require an installed FFprobe. Windows x64 publication has been built with the .NET
shared runtime; it contains no FFprobe executable and is not a self-contained FFprobe
distribution. No real MP4/MKV analysis is claimed. The WPF application was not launched
because startup automatically migrates the current user's local database; that side
effect was not safe to perform as part of this verification.
