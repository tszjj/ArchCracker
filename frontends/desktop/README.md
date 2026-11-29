# Desktop frontend (Avalonia 12 / .NET 10)

Windows x64 development shell for W3. Linux/macOS remain build/test targets only; W4 packaging is out of scope.

## Scope

- Drag/drop or pick archive; show format/encryption/volume info.
- Tabs: dictionary / mask / brute / rules.
- Thread count, fast/strict mode.
- Progress, rate, ETA, pause/resume/stop.
- Result: password, copy, report; no automatic extraction.
- Error classification: unencrypted/empty/corrupt/missing volume/unsupported/header-encrypted.

## Integration

- P/Invoke `acx.dll`/`libacx.so`/`libacx.dylib` via `[LibraryImport]`.
- Callbacks: progress/hit/log; keep delegates alive; no UI work on native threads.
- Sidecar mode is a reserved configuration only; the in-process DLL is the W3 execution path.
- Long operations never on the UI thread.

## Packaging

- Windows: MSIX or Inno Setup; EV/OV signing; Defender false-positive check.
- macOS: universal binary, hardened runtime, notarization, DMG; not Mac App Store.
- Linux: AppImage + Flatpak.

## Status

W3-002…W3-006 are implemented on `main`: Avalonia 12 / .NET 10 MVVM shell, NativeBridge and SafeHandle, theme/i18n, Setup/Run/Result, four attack modes, estimates/checkpoint resume, statistics/text reports, error classification, redacted diagnostics, and 87 desktop tests. The historical `windows-gui` branch was merged and deleted. RAR uses an external `UnRAR t`; automatic extraction is out of scope. See `docs/W3-SIGNOFF.md` for signoff status.
