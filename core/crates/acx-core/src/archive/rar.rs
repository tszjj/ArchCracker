// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

//! RAR engine backed by a user-installed `UnRAR.exe`.
//!
//! This is deliberately a whole-archive test: the UnRAR command line has no
//! multi-password session, and its listing output is localized, so parsing a
//! "smallest entry" is not reliable. W1-003 accepts the extra cost to keep the
//! correctness and licensing boundary simple. Clean-room header/KDF probes can
//! later reject most candidates before this process runs.

use super::info::{ArchiveFormat, ArchiveInfo, Encryption, PasswordTest};
use super::rar5_verify::Rar5Verifier;
use super::source::ArchiveSource;
use super::{ArchiveSession, ArchiveSessionFactory, ArchiveStats, FilterCounts};
use crate::engines::external::{self, CancelToken, ExternalOutput, DEFAULT_TIMEOUT};
use crate::error::{AcxError, Result};
use std::ffi::OsString;
use std::fs::File;
use std::io::Read;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicU64, Ordering};
use std::sync::Arc;
use std::time::Duration;

#[derive(Debug, Default)]
struct RarCounters {
    fast_rejected: AtomicU64,
    full_attempted: AtomicU64,
    external_attempts: AtomicU64,
    external_confirmed: AtomicU64,
    encoding_skipped: AtomicU64,
}

/// One RAR session, owned by a scheduler worker.
pub struct RarSession {
    path: PathBuf,
    engine: PathBuf,
    info: ArchiveInfo,
    timeout: Duration,
    cancel: Option<CancelToken>,
    fast: Option<Rar5Verifier>,
    fast_filter: bool,
    counters: Arc<RarCounters>,
    /// RAR4 `MHD_PASSWORD` flag from the unencrypted main header. Cached so
    /// per-candidate tests do not re-open the archive.
    rar4_header_encrypted: bool,
    /// Set when the OEM code page cannot represent the current variant.
    last_variant_skipped: bool,
}

impl RarSession {
    /// Open a RAR archive using a discovered user-installed engine.
    ///
    /// Split volumes are resolved first; UnRAR always receives the first volume.
    pub fn open(path: &Path) -> Result<Self> {
        let source = ArchiveSource::resolve(path)?;
        ensure_rar(source.format)?;
        ensure_complete_volumes(&source)?;
        let engine = external::find_unrar()?;
        let first = source.first_path().to_path_buf();
        let info = preflight(&first, source.format, &engine)?;
        let fast = Rar5Verifier::from_source(&source);
        Ok(Self::with_info(
            &first,
            engine,
            info,
            fast,
            true,
            Arc::new(RarCounters::default()),
        ))
    }

    /// Open with an explicit engine path (used by tests and diagnostics).
    pub fn open_with_engine(path: &Path, format: ArchiveFormat, engine: PathBuf) -> Result<Self> {
        ensure_rar(format)?;
        let info = preflight(path, format, &engine)?;
        let fast = ArchiveSource::resolve(path)
            .ok()
            .and_then(|source| Rar5Verifier::from_source(&source));
        Ok(Self::with_info(
            path,
            engine,
            info,
            fast,
            true,
            Arc::new(RarCounters::default()),
        ))
    }

    /// Build a session around metadata that is already known.
    fn with_info(
        path: &Path,
        engine: PathBuf,
        info: ArchiveInfo,
        fast: Option<Rar5Verifier>,
        fast_filter: bool,
        counters: Arc<RarCounters>,
    ) -> Self {
        // Reading 12 bytes is cheap once per worker; header encryption must be
        // known before exit-1 classification so a corrupt plain archive is not
        // silently reported as a wrong password.
        let rar4_header_encrypted =
            info.format == ArchiveFormat::Rar4 && rar4_header_encrypted(path).unwrap_or(false);
        Self {
            path: path.to_path_buf(),
            engine,
            info,
            timeout: DEFAULT_TIMEOUT,
            cancel: None,
            fast,
            fast_filter,
            counters,
            rar4_header_encrypted,
            last_variant_skipped: false,
        }
    }

    /// Override the per-process timeout (useful for large local fixtures).
    pub fn with_timeout(mut self, timeout: Duration) -> Self {
        self.timeout = timeout;
        self
    }
}

impl ArchiveSession for RarSession {
    fn info(&self) -> &ArchiveInfo {
        &self.info
    }

    fn test_password(&mut self, password: &[u8]) -> Result<PasswordTest> {
        self.last_variant_skipped = false;
        if !self.info.whole_archive {
            return Err(AcxError::NotEncrypted);
        }

        // UnRAR's password prompt is line-oriented. A newline cannot be
        // represented through stdin; report it as a miss rather than silently
        // testing a truncated password.
        if password_has_line_break(password) {
            // Entered the full path but cannot be passed through stdin; keep
            // the attempts equation balanced (never a fast-filter rejection).
            self.counters.full_attempted.fetch_add(1, Ordering::Relaxed);
            return Ok(PasswordTest::Miss);
        }

        // RAR5 only: a check-value mismatch is a safe fast reject. A possible
        // hit is still confirmed by the external UnRAR oracle below. RAR4,
        // non-ASCII passwords, missing check values and parse failures fall
        // through to the oracle.
        if self.fast_filter {
            if let Some(fast) = &self.fast {
                if let Some(matches) = fast.verify(password) {
                    if !matches {
                        self.counters.fast_rejected.fetch_add(1, Ordering::Relaxed);
                        return Ok(PasswordTest::Miss);
                    }
                }
            }
        }

        // A candidate that the OEM code page cannot represent (or a raw
        // non-UTF-8 variant) is a miss for this variant, not a job failure.
        let Ok(encoded) = external::encode_password(password) else {
            self.last_variant_skipped = true;
            self.counters
                .encoding_skipped
                .fetch_add(1, Ordering::Relaxed);
            return Ok(PasswordTest::Miss);
        };
        // Every external invocation is a full verification attempt. Count it
        // before the call so cancelled/timed-out attempts are still visible.
        self.counters.full_attempted.fetch_add(1, Ordering::Relaxed);
        self.counters
            .external_attempts
            .fetch_add(1, Ordering::Relaxed);
        let output = external::run_cancellable(
            &self.engine,
            test_args(&self.path),
            Some(encoded.as_ref()),
            self.timeout,
            self.cancel.as_ref(),
        )?;
        if output.cancelled {
            return Err(AcxError::Cancelled);
        }
        if output.timed_out {
            return Err(AcxError::External(format!(
                "UnRAR timed out after {:?} while testing a candidate",
                self.timeout
            )));
        }
        if let Some(volume) = missing_volume_message(&output) {
            return Err(AcxError::MissingVolume(volume));
        }

        match classify_test_exit(self.info.format, self.rar4_header_encrypted, &output) {
            Some(PasswordTest::Hit) => {
                self.counters
                    .external_confirmed
                    .fetch_add(1, Ordering::Relaxed);
                Ok(PasswordTest::Hit)
            }
            Some(PasswordTest::Miss) => Ok(PasswordTest::Miss),
            None => Err(engine_failure("test", &output)),
        }
    }

    fn set_cancel_token(&mut self, token: CancelToken) {
        self.cancel = Some(token);
    }

    fn was_variant_skipped(&self) -> bool {
        self.last_variant_skipped
    }
}

/// Opens a fresh [`RarSession`] per scheduler worker.
///
/// The archive is probed once, when the factory is created, and every worker
/// reuses that metadata. Probing inside `open()` would start `unrar t -p-`
/// (and `l -p-` for encrypted archives) once per worker, adding about `2N`
/// engine processes before `-t N` tests any candidate.
#[derive(Debug)]
pub struct RarFactory {
    /// Archive path. Changing it after construction leaves `info` stale; create
    /// a new factory instead.
    pub path: PathBuf,
    engine: PathBuf,
    info: ArchiveInfo,
    fast: Option<Rar5Verifier>,
    fast_filter: bool,
    counters: Arc<RarCounters>,
}

impl RarFactory {
    /// Discover the user-installed engine and probe the archive once.
    pub fn new(path: PathBuf) -> Result<Self> {
        let source = ArchiveSource::resolve(&path)?;
        ensure_rar(source.format)?;
        ensure_complete_volumes(&source)?;
        let engine = external::find_unrar()?;
        let first = source.first_path().to_path_buf();
        let info = preflight(&first, source.format, &engine)?;
        Ok(Self::with_cached_info(first, engine, info))
    }

    /// Explicit engine path; still probes the archive once.
    pub fn with_engine(path: PathBuf, engine: PathBuf) -> Result<Self> {
        let source = ArchiveSource::resolve(&path)?;
        ensure_rar(source.format)?;
        ensure_complete_volumes(&source)?;
        let first = source.first_path().to_path_buf();
        let info = preflight(&first, source.format, &engine)?;
        Ok(Self::with_cached_info(first, engine, info))
    }

    /// Reuse metadata returned by [`super::preflight`] without probing again.
    ///
    /// The CLI already probes to print the archive summary; this constructor
    /// keeps that single probe instead of paying for a second one. The metadata
    /// must have been produced for `path`; a mismatch is rejected so a stale
    /// `whole_archive` flag cannot turn an unencrypted archive into a hit.
    pub fn from_info(path: PathBuf, info: ArchiveInfo) -> Result<Self> {
        ensure_rar(info.format)?;
        let source = match ArchiveSource::resolve(&path) {
            Ok(source) => source,
            Err(_) if !same_archive(&path, &info.path) => {
                return Err(AcxError::Unsupported(
                    "cached RAR metadata belongs to a different archive".to_string(),
                ));
            }
            Err(error) => return Err(error),
        };
        ensure_rar(source.format)?;
        ensure_complete_volumes(&source)?;
        let first = source.first_path().to_path_buf();
        if !same_archive(&first, &info.path) {
            return Err(AcxError::Unsupported(
                "cached RAR metadata belongs to a different archive".to_string(),
            ));
        }
        let engine = external::find_unrar()?;
        Ok(Self::with_cached_info(first, engine, info))
    }

    /// Build a factory around already-probed metadata.
    ///
    /// No engine process is started here or in [`ArchiveSessionFactory::open`].
    /// The caller is responsible for passing metadata produced for `path`, and
    /// must not modify the archive while this factory is in use: the metadata
    /// is a snapshot, not a live view.
    fn with_cached_info(path: PathBuf, engine: PathBuf, info: ArchiveInfo) -> Self {
        let fast = ArchiveSource::resolve(&path)
            .ok()
            .and_then(|source| Rar5Verifier::from_source(&source));
        Self {
            path,
            engine,
            info,
            fast,
            fast_filter: true,
            counters: Arc::new(RarCounters::default()),
        }
    }

    /// Disable the RAR5 check-value fast reject (`--strict` /
    /// `--rar-no-fast-reject`). The external oracle still confirms every hit.
    pub fn with_fast_filter(mut self, enabled: bool) -> Self {
        self.fast_filter = enabled;
        self
    }

    /// Metadata probed when this factory was created.
    pub fn info(&self) -> &ArchiveInfo {
        &self.info
    }
}

impl ArchiveSessionFactory for RarFactory {
    fn open(&self) -> Result<Box<dyn ArchiveSession>> {
        // Clone cached metadata only: opening a worker must not start UnRAR.
        Ok(Box::new(RarSession::with_info(
            &self.path,
            self.engine.clone(),
            self.info.clone(),
            self.fast.clone(),
            self.fast_filter,
            Arc::clone(&self.counters),
        )))
    }

    fn stats(&self) -> ArchiveStats {
        let fast_rejected = self.counters.fast_rejected.load(Ordering::Relaxed);
        ArchiveStats {
            fast_rejected,
            full_attempted: self.counters.full_attempted.load(Ordering::Relaxed),
            external_attempts: self.counters.external_attempts.load(Ordering::Relaxed),
            external_confirmed: self.counters.external_confirmed.load(Ordering::Relaxed),
            encoding_skipped: self.counters.encoding_skipped.load(Ordering::Relaxed),
            by_filter: FilterCounts {
                rar5_check_value: fast_rejected,
                ..Default::default()
            },
        }
    }
}

/// Compare two paths, resolving them when possible so `.\a.rar` and `a.rar`
/// are recognized as the same archive on Windows.
fn same_archive(left: &Path, right: &Path) -> bool {
    if left == right {
        return true;
    }
    match (std::fs::canonicalize(left), std::fs::canonicalize(right)) {
        (Ok(left), Ok(right)) => left == right,
        _ => false,
    }
}

/// Reject a RAR volume set whose named next part is absent and whose main
/// header says it is a multi-volume archive. UnRAR would otherwise open the
/// first volume and only fail while testing a candidate.
fn ensure_complete_volumes(source: &ArchiveSource) -> Result<()> {
    // A single `.part1.rar` with a volume flag is the unambiguous case: the
    // archive says another part exists, but none is present. For multi-part
    // sets we let UnRAR report the exact missing volume; size heuristics would
    // misclassify a complete set whose last part happens to be full-size.
    if source.parts.len() != 1 {
        return Ok(());
    }
    let Some(next) = source.missing_next_part() else {
        return Ok(());
    };
    if rar_volume_flag(source.first_path(), source.format)? {
        return Err(AcxError::MissingVolume(next.display().to_string()));
    }
    Ok(())
}

fn rar_volume_flag(path: &Path, format: ArchiveFormat) -> Result<bool> {
    let mut file = File::open(path)?;
    let mut head = [0u8; 32];
    let mut filled = 0;
    while filled < head.len() {
        match file.read(&mut head[filled..]) {
            Ok(0) => break,
            Ok(read) => filled += read,
            Err(error) => return Err(AcxError::Io(error)),
        }
    }
    let head = &head[..filled];

    match format {
        ArchiveFormat::Rar4 => {
            if head.len() < 12 || !head.starts_with(b"Rar!\x1a\x07\x00") || head[9] != 0x73 {
                return Ok(false);
            }
            let flags = u16::from_le_bytes([head[10], head[11]]);
            Ok(flags & 0x0001 != 0)
        }
        ArchiveFormat::Rar5 => {
            if head.len() < 16 || !head.starts_with(b"Rar!\x1a\x07\x01\x00") {
                return Ok(false);
            }
            let mut offset = 12;
            let Some(_header_size) = read_vint(head, &mut offset) else {
                return Ok(false);
            };
            let Some(header_type) = read_vint(head, &mut offset) else {
                return Ok(false);
            };
            if header_type != 1 {
                return Ok(false);
            }
            // RAR5 main header: header flags, optional extra/data sizes, then
            // archive flags (where MHFL_VOLUME lives).
            let Some(header_flags) = read_vint(head, &mut offset) else {
                return Ok(false);
            };
            if header_flags & 0x0001 != 0 {
                let Some(_extra_size) = read_vint(head, &mut offset) else {
                    return Ok(false);
                };
            }
            if header_flags & 0x0002 != 0 {
                let Some(_data_size) = read_vint(head, &mut offset) else {
                    return Ok(false);
                };
            }
            let Some(archive_flags) = read_vint(head, &mut offset) else {
                return Ok(false);
            };
            Ok(archive_flags & 0x0001 != 0)
        }
        _ => Ok(false),
    }
}

fn read_vint(data: &[u8], offset: &mut usize) -> Option<u64> {
    let mut value = 0u64;
    let mut shift = 0u32;
    loop {
        let byte = *data.get(*offset)?;
        *offset += 1;
        value |= u64::from(byte & 0x7f) << shift;
        if byte & 0x80 == 0 {
            return Some(value);
        }
        shift += 7;
        if shift > 63 {
            return None;
        }
    }
}

/// Reject non-RAR formats before starting an external process.
fn ensure_rar(format: ArchiveFormat) -> Result<()> {
    if matches!(format, ArchiveFormat::Rar4 | ArchiveFormat::Rar5) {
        Ok(())
    } else {
        Err(AcxError::Unsupported(format!(
            "not a RAR archive (format {})",
            format.as_str()
        )))
    }
}

/// Classify one candidate-test result for the archive format.
///
/// RAR5 reports a wrong password as 11. RAR4 reports the same condition as 3
/// ("checksum error in the encrypted file"), so 3 is a miss only for RAR4;
/// for RAR5 it remains an external error because it usually means corruption.
///
/// Some header-encrypted RAR4 archives (notably single-entry, solid archives
/// with a recovery record) make UnRAR exit 1 instead of 3 for a wrong password:
/// it reports "Unexpected end of archive" rather than a checksum error. That
/// still means the supplied password could not decrypt the headers, so it is a
/// miss, not a fatal engine error. This is recognised only when the archive's
/// main header actually carries the `MHD_PASSWORD` flag and the output carries
/// the exact signature; otherwise the exit stays a hard error so a real engine
/// or IO problem is not hidden as a wrong password.
fn classify_test_exit(
    format: ArchiveFormat,
    rar4_header_encrypted: bool,
    output: &ExternalOutput,
) -> Option<PasswordTest> {
    match output.code {
        Some(0) => Some(PasswordTest::Hit),
        Some(11) => Some(PasswordTest::Miss),
        Some(3) if format == ArchiveFormat::Rar4 => Some(PasswordTest::Miss),
        Some(1)
            if format == ArchiveFormat::Rar4
                && rar4_header_encrypted
                && header_decrypt_failure(output) =>
        {
            Some(PasswordTest::Miss)
        }
        _ => None,
    }
}

/// UnRAR's exit-1 "wrong password" signature for a damaged RAR4 `-hp` header.
///
/// UnRAR may write diagnostics to either stream depending on the command and
/// version, so both are scanned. The ASCII signature survives OEM/GBK output
/// (both are ASCII-compatible); a localised message stays an engine error.
fn header_decrypt_failure(output: &ExternalOutput) -> bool {
    [&output.stdout, &output.stderr].iter().any(|bytes| {
        let text = String::from_utf8_lossy(bytes);
        text.contains("Unexpected end of archive") && !text.contains("Checksum error")
    })
}

/// Probe exit codes and determine whether the archive is encrypted.
fn preflight(path: &Path, format: ArchiveFormat, engine: &Path) -> Result<ArchiveInfo> {
    let test = external::run(engine, preflight_args(path), None, DEFAULT_TIMEOUT)?;
    if test.timed_out {
        return Err(AcxError::External(format!(
            "UnRAR preflight timed out after {:?}",
            DEFAULT_TIMEOUT
        )));
    }
    if let Some(volume) = missing_volume_message(&test) {
        return Err(AcxError::MissingVolume(volume));
    }

    match test.code {
        Some(0) => Ok(ArchiveInfo {
            path: path.to_path_buf(),
            format,
            encryption: Encryption::None,
            selected: None,
            whole_archive: false,
            header_encrypted: false,
            entries: Vec::new(),
        }),
        Some(11) => {
            // Encrypted. `l -p-` succeeds for file-encrypted headers and fails
            // for header-encrypted archives; both are tested the same way, but
            // the distinction is useful in diagnostics.
            let listing = external::run(engine, listing_args(path), None, DEFAULT_TIMEOUT)?;
            if listing.timed_out {
                return Err(AcxError::External(format!(
                    "UnRAR listing timed out after {:?}",
                    DEFAULT_TIMEOUT
                )));
            }
            match listing.code {
                Some(0) | Some(11) => Ok(encrypted_info(path, format)),
                _ => Err(engine_failure("listing", &listing)),
            }
        }
        Some(3) if format == ArchiveFormat::Rar4 => {
            // RAR4 uses exit 3 for a missing/wrong password. A successful
            // listing then marks encrypted entries with `*`; a failed listing
            // is only trusted as header encryption when the RAR4 main-header
            // flag says so. Otherwise the archive is damaged, not encrypted.
            let listing = external::run(engine, listing_args(path), None, DEFAULT_TIMEOUT)?;
            if listing.timed_out {
                return Err(AcxError::External(format!(
                    "UnRAR listing timed out after {:?}",
                    DEFAULT_TIMEOUT
                )));
            }
            match listing.code {
                Some(3) if rar4_header_encrypted(path)? => Ok(encrypted_info(path, format)),
                Some(0) if listing_marks_encrypted(&listing.stdout) => {
                    Ok(encrypted_info(path, format))
                }
                Some(0) => Err(engine_failure("preflight", &test)),
                _ => Err(engine_failure("listing", &listing)),
            }
        }
        _ => Err(engine_failure("preflight", &test)),
    }
}

/// RAR4 main-header flag for encrypted headers (`MHD_PASSWORD`).
const RAR4_MAIN_HEADER_ENCRYPTED: u16 = 0x0080;

/// Read the unencrypted RAR4 main header and check its header-encryption flag.
///
/// RAR4 writes the marker, block CRC, block type, and flags before encrypting
/// the rest of the header, so these 12 bytes remain readable even for `-hp`.
fn rar4_header_encrypted(path: &Path) -> Result<bool> {
    let mut file = std::fs::File::open(path)?;
    let mut header = [0u8; 12];
    file.read_exact(&mut header)?;
    Ok(rar4_header_is_encrypted(&header))
}

fn rar4_header_is_encrypted(header: &[u8]) -> bool {
    if header.len() < 12 || !header.starts_with(b"Rar!\x1a\x07\x00") || header[9] != 0x73 {
        return false;
    }
    let flags = u16::from_le_bytes([header[10], header[11]]);
    flags & RAR4_MAIN_HEADER_ENCRYPTED != 0
}

fn encrypted_info(path: &Path, format: ArchiveFormat) -> ArchiveInfo {
    ArchiveInfo {
        path: path.to_path_buf(),
        format,
        encryption: Encryption::Rar,
        selected: None,
        whole_archive: true,
        header_encrypted: false,
        entries: Vec::new(),
    }
}

/// RAR's console listing prefixes encrypted entries with `*`.
///
/// This is only used to tell RAR4's exit-3 "wrong password" apart from a
/// corrupt but unencrypted archive; sizes, dates, and names are still not
/// parsed from the localized listing.
fn listing_marks_encrypted(stdout: &[u8]) -> bool {
    stdout
        .split(|byte| *byte == b'\n')
        .any(|line| line.starts_with(b"*"))
}

fn preflight_args(path: &Path) -> Vec<OsString> {
    vec![
        "t".into(),
        "-cfg-".into(),
        "-c-".into(),
        "-idq".into(),
        "-p-".into(),
        command_path(path).into_os_string(),
    ]
}

fn listing_args(path: &Path) -> Vec<OsString> {
    // `-idq` suppresses `l` output entirely, including the `*` marker that
    // distinguishes an encrypted RAR4 entry from a corrupt archive.
    vec![
        "l".into(),
        "-cfg-".into(),
        "-c-".into(),
        "-p-".into(),
        command_path(path).into_os_string(),
    ]
}

fn test_args(path: &Path) -> Vec<OsString> {
    vec![
        "t".into(),
        "-cfg-".into(),
        "-c-".into(),
        "-idq".into(),
        "-p".into(),
        command_path(path).into_os_string(),
    ]
}

/// UnRAR parses a leading `-` as a switch and has no `--` escape. Resolve the
/// archive to an absolute path so a file such as `-archive.rar` is still data.
fn command_path(path: &Path) -> PathBuf {
    std::path::absolute(path).unwrap_or_else(|_| path.to_path_buf())
}

fn password_has_line_break(password: &[u8]) -> bool {
    password.iter().any(|byte| *byte == b'\n' || *byte == b'\r')
}

/// Extract UnRAR's missing-volume path from its diagnostic output.
///
/// UnRAR writes this line in English for the shipped Windows build. The
/// Chinese literal is kept as a fallback; an unrecognized locale simply falls
/// back to the generic external error.
fn missing_volume_message(output: &ExternalOutput) -> Option<String> {
    for bytes in [&output.stderr, &output.stdout] {
        let text = String::from_utf8_lossy(bytes);
        for line in text.lines() {
            let lower = line.to_ascii_lowercase();
            if let Some(position) = lower.find("cannot find volume") {
                let path = line[position + "cannot find volume".len()..].trim();
                let path = path.trim_start_matches([':', ' ']);
                if !path.is_empty() {
                    return Some(path.to_string());
                }
            }
            if line.contains("找不到卷") || line.contains("缺少卷") {
                return Some(line.trim().to_string());
            }
        }
    }
    None
}

/// Normalize an unexpected external exit into an actionable error.
fn engine_failure(action: &str, output: &ExternalOutput) -> AcxError {
    let stderr = String::from_utf8_lossy(&output.stderr);
    let detail = stderr.trim();
    let detail = if detail.is_empty() {
        String::new()
    } else {
        format!(": {detail}")
    };
    AcxError::External(format!(
        "UnRAR {action} failed with exit code {}{detail}",
        output
            .code
            .map_or_else(|| "unknown".to_string(), |code| code.to_string())
    ))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::archive::FastFilterKind;

    #[test]
    fn preflight_arguments_never_contain_a_password() {
        let args = preflight_args(Path::new("archive.rar"));
        assert!(args
            .iter()
            .all(|arg| !arg.to_string_lossy().contains("P@ss")));
        assert!(args.iter().any(|arg| arg == "-p-"));
    }

    #[test]
    fn test_arguments_prompt_instead_of_embedding_password() {
        let args = test_args(Path::new("archive.rar"));
        assert!(args.iter().any(|arg| arg == "-p"));
        assert!(args
            .iter()
            .all(|arg| !arg.to_string_lossy().contains("P@ss")));
    }

    #[test]
    fn archive_path_is_made_absolute_to_avoid_switch_parsing() {
        let path = command_path(Path::new("-archive.rar"));
        assert!(path.is_absolute());
        assert!(!path.to_string_lossy().starts_with('-'));
    }

    #[test]
    fn newline_password_is_detected() {
        assert!(password_has_line_break(b"abc\ndef"));
        assert!(password_has_line_break(b"abc\rdef"));
        assert!(!password_has_line_break(b"normal"));
    }

    fn test_output(code: Option<i32>, stdout: &[u8], stderr: &[u8]) -> ExternalOutput {
        ExternalOutput {
            code,
            stdout: stdout.to_vec(),
            stderr: stderr.to_vec(),
            timed_out: false,
            cancelled: false,
        }
    }

    #[test]
    fn rar4_wrong_password_exit_is_a_miss() {
        assert_eq!(
            classify_test_exit(ArchiveFormat::Rar4, false, &test_output(Some(3), b"", b"")),
            Some(PasswordTest::Miss)
        );
        assert_eq!(
            classify_test_exit(ArchiveFormat::Rar4, false, &test_output(Some(0), b"", b"")),
            Some(PasswordTest::Hit)
        );
        assert_eq!(
            classify_test_exit(ArchiveFormat::Rar5, false, &test_output(Some(11), b"", b"")),
            Some(PasswordTest::Miss)
        );
    }

    #[test]
    fn rar5_corrupt_archive_exit_is_not_a_miss() {
        assert_eq!(
            classify_test_exit(ArchiveFormat::Rar5, false, &test_output(Some(3), b"", b"")),
            None
        );
    }

    #[test]
    fn rar4_header_decrypt_failure_exit_one_is_a_miss() {
        let stderr = b"Enter password (will not be echoed):\r\nUnexpected end of archive";
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                true,
                &test_output(Some(1), b"", stderr)
            ),
            Some(PasswordTest::Miss)
        );
        // The signature may appear on stdout instead of stderr.
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                true,
                &test_output(Some(1), stderr, b"")
            ),
            Some(PasswordTest::Miss)
        );
        // Not header-encrypted: the same signature must stay a hard error so a
        // damaged plain or file-encrypted archive is not hidden as a miss.
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                false,
                &test_output(Some(1), b"", stderr)
            ),
            None
        );
        // Without the specific signature, exit 1 must remain a hard error.
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                true,
                &test_output(Some(1), b"", b"Unexpected end of archive\nChecksum error")
            ),
            None
        );
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                true,
                &test_output(Some(1), b"", b"disk read error")
            ),
            None
        );
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar5,
                true,
                &test_output(Some(1), b"", b"Unexpected end of archive")
            ),
            None
        );
    }

    #[test]
    fn rar4_localized_exit_one_signature_stays_a_hard_error() {
        // GBK bytes for a localised message; the ASCII signature is absent.
        let localized = "归档意外结束".as_bytes();
        assert_eq!(
            classify_test_exit(
                ArchiveFormat::Rar4,
                true,
                &test_output(Some(1), b"", localized)
            ),
            None
        );
    }

    #[test]
    fn rar4_main_header_flag_detects_header_encryption() {
        let mut header = [0u8; 12];
        header[..7].copy_from_slice(b"Rar!\x1a\x07\x00");
        header[9] = 0x73;
        assert!(!rar4_header_is_encrypted(&header));

        header[10] = 0x80;
        assert!(rar4_header_is_encrypted(&header));

        let mut rar5 = [0u8; 12];
        rar5[..8].copy_from_slice(b"Rar!\x1a\x07\x01\x00");
        rar5[9] = 0x73;
        assert!(!rar4_header_is_encrypted(&rar5));
        assert!(!rar4_header_is_encrypted(&[]));
    }

    #[test]
    fn listing_marker_identifies_encrypted_rar4_entries() {
        assert!(listing_marks_encrypted(
            b" Attributes      Size     Date    Time   Name\n\
              *   I.A....        24  2026-11-24 22:29  hello.txt\n"
        ));
        assert!(!listing_marks_encrypted(
            b" Attributes      Size     Date    Time   Name\n\
                  I.A....        24  2026-11-24 22:29  hello.txt\n"
        ));
    }

    #[test]
    fn factory_open_reuses_cached_info_without_starting_the_engine() {
        let info = ArchiveInfo {
            path: PathBuf::from("archive.rar"),
            format: ArchiveFormat::Rar5,
            encryption: Encryption::Rar,
            selected: None,
            whole_archive: true,
            header_encrypted: false,
            entries: Vec::new(),
        };
        let factory = RarFactory::with_cached_info(
            PathBuf::from("archive.rar"),
            PathBuf::from("definitely-not-an-unrar-binary"),
            info,
        );

        // Opening a worker must only clone the cached metadata. A missing
        // engine would surface here if `open` still ran the preflight.
        let first = factory.open().expect("cached open");
        let second = factory.open().expect("cached open");
        assert_eq!(first.info().format, ArchiveFormat::Rar5);
        assert_eq!(first.info().encryption, Encryption::Rar);
        assert!(first.info().whole_archive);
        assert_eq!(second.info().format, ArchiveFormat::Rar5);
        assert_eq!(factory.info().format, ArchiveFormat::Rar5);
    }

    #[test]
    fn from_info_rejects_non_rar_metadata_before_probing() {
        let info = ArchiveInfo {
            path: PathBuf::from("archive.zip"),
            format: ArchiveFormat::Zip,
            encryption: Encryption::ZipCrypto,
            selected: Some(0),
            whole_archive: false,
            header_encrypted: false,
            entries: Vec::new(),
        };
        let error = RarFactory::from_info(PathBuf::from("archive.zip"), info)
            .expect_err("ZIP metadata must be rejected");
        assert!(matches!(error, AcxError::Unsupported(_)));
    }

    #[test]
    fn from_info_rejects_metadata_for_a_different_archive() {
        let info = ArchiveInfo {
            path: PathBuf::from("one.rar"),
            format: ArchiveFormat::Rar5,
            encryption: Encryption::Rar,
            selected: None,
            whole_archive: true,
            header_encrypted: false,
            entries: Vec::new(),
        };
        let error = RarFactory::from_info(PathBuf::from("two.rar"), info)
            .expect_err("metadata for another archive must be rejected");
        assert!(matches!(error, AcxError::Unsupported(_)));
    }

    #[test]
    fn rar5_volume_flag_reads_archive_flags_not_header_flags() {
        // RAR5 main header: size(vint), type=1, header flags=0x05 (extra area),
        // extra size=7, then archive flags. Only the archive flag 0x0001 means
        // the archive is part of a multi-volume set.
        let mut header = [0u8; 32];
        header[..8].copy_from_slice(b"Rar!\x1a\x07\x01\x00");
        header[12] = 0x05; // header size (value irrelevant here)
        header[13] = 0x01; // main header type
        header[14] = 0x05; // common header flags: extra area + unknown-skip
        header[15] = 0x07; // extra area size
        header[16] = 0x00; // archive flags: single volume
        let path = temp_header("rar5-single", &header);
        assert!(!rar_volume_flag(&path, ArchiveFormat::Rar5).expect("parse"));
        std::fs::write(&path, {
            let mut split = header;
            split[16] = 0x01; // MHFL_VOLUME in archive flags
            split
        })
        .expect("write split header");
        assert!(rar_volume_flag(&path, ArchiveFormat::Rar5).expect("parse"));
        let _ = std::fs::remove_file(path);
    }

    #[test]
    fn rar4_volume_flag_is_read() {
        let mut header = [0u8; 12];
        header[..7].copy_from_slice(b"Rar!\x1a\x07\x00");
        header[9] = 0x73; // main header
        header[10] = 0x00;
        let path = temp_header("rar4-single", &header);
        assert!(!rar_volume_flag(&path, ArchiveFormat::Rar4).expect("parse"));
        header[10] = 0x01; // MHD_VOLUME
        std::fs::write(&path, header).expect("write volume header");
        assert!(rar_volume_flag(&path, ArchiveFormat::Rar4).expect("parse"));
        let _ = std::fs::remove_file(path);
    }

    fn temp_header(tag: &str, bytes: &[u8]) -> PathBuf {
        let nanos = std::time::SystemTime::now()
            .duration_since(std::time::UNIX_EPOCH)
            .map(|elapsed| elapsed.as_nanos())
            .unwrap_or(0);
        let mut dir = std::env::current_exe().unwrap_or_default();
        if dir.pop() {
            dir.pop();
        }
        dir.push("acx-test-tmp");
        let _ = std::fs::create_dir_all(&dir);
        let path = dir.join(format!(
            "acx-rar-header-{tag}-{}-{nanos}.bin",
            std::process::id()
        ));
        std::fs::write(&path, bytes).expect("write header fixture");
        path
    }

    #[test]
    fn missing_engine_is_an_external_error() {
        let error = match RarSession::open_with_engine(
            Path::new("missing.rar"),
            ArchiveFormat::Rar5,
            PathBuf::from("definitely-not-an-unrar-binary"),
        ) {
            Ok(_) => panic!("missing engine must fail"),
            Err(error) => error,
        };
        assert!(matches!(error, AcxError::External(_)));
    }

    #[test]
    fn rar5_filter_has_stable_label_and_bucket() {
        let mut counts = FilterCounts::default();
        counts.bump(FastFilterKind::Rar5CheckValue);
        assert_eq!(counts.rar5_check_value, 1);
        assert_eq!(counts.total(), 1);
        assert_eq!(FastFilterKind::Rar5CheckValue.as_str(), "rar5_check_value");
    }
}
