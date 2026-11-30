// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

//! Deterministic external-engine discovery.
//!
//! W4-002 supports the currently implemented external engine only: UnRAR.
//! hashcat is intentionally absent because the project has no hashcat backend.

use crate::error::{AcxError, Result};
use sha2::{Digest, Sha256};
use std::env;
use std::ffi::OsString;
use std::fs;
use std::path::{Path, PathBuf};

/// Where a discovered UnRAR executable came from.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum UnrarSource {
    Bundled,
    EnvironmentOverride,
    UserSpecified,
    WinRARInstall,
    Path,
}

impl UnrarSource {
    /// Stable label for CLI/UI status. It never contains a filesystem path.
    pub fn as_str(self) -> &'static str {
        match self {
            Self::Bundled => "bundled",
            Self::EnvironmentOverride => "environment",
            Self::UserSpecified => "user-specified",
            Self::WinRARInstall => "winrar-install",
            Self::Path => "path",
        }
    }
}

/// A discovered external engine with non-sensitive provenance.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DiscoveredUnrar {
    pub path: PathBuf,
    pub source: UnrarSource,
    pub bundled_version: Option<String>,
}

/// Inputs that would otherwise come from the process environment.
///
/// Keeping these explicit makes discovery order testable without mutating
/// global environment variables in parallel tests.
#[derive(Debug, Default, Clone)]
pub struct UnrarDiscoveryEnv {
    pub bundled_roots: Vec<PathBuf>,
    pub environment_override: Option<OsString>,
    pub user_specified: Vec<PathBuf>,
    pub winrar_roots: Vec<PathBuf>,
    pub path_directories: Vec<OsString>,
}

/// Discover UnRAR using W4 canonical order, restricted to supported engines.
///
/// Order: verified bundled copy → `ACX_UNRAR` → WinRAR install directories →
/// `PATH` → explicit user paths. A bundled file whose SHA-256 does not match
/// its manifest is a hard integrity failure; the function never falls back to
/// another source in that case.
pub fn discover_unrar_with(env: &UnrarDiscoveryEnv) -> Result<DiscoveredUnrar> {
    let manifest = read_bundled_manifest(env)?;
    let bundled_version = manifest
        .as_ref()
        .and_then(|manifest| manifest.unrar_version.clone());

    for root in &env.bundled_roots {
        let candidate = root.join("third_party").join("unrar").join(exe_name());
        if !candidate.is_file() {
            continue;
        }
        let Some(expected) = manifest
            .as_ref()
            .and_then(|manifest| manifest.unrar_sha256.as_ref())
        else {
            return Err(AcxError::EngineIntegrity(
                "bundled UnRAR found but third_party/manifest.json has no matching SHA-256"
                    .to_string(),
            ));
        };
        let actual = file_sha256(&candidate)?;
        if !expected.eq_ignore_ascii_case(&actual) {
            return Err(AcxError::EngineIntegrity(format!(
                "bundled UnRAR SHA-256 mismatch: expected {expected}, got {actual}"
            )));
        }
        return Ok(DiscoveredUnrar {
            path: candidate,
            source: UnrarSource::Bundled,
            bundled_version,
        });
    }

    if let Some(raw) = env.environment_override.as_ref() {
        let path = PathBuf::from(raw);
        if path.is_file() {
            return Ok(DiscoveredUnrar {
                path,
                source: UnrarSource::EnvironmentOverride,
                bundled_version: None,
            });
        }
        return Err(AcxError::EngineMissing(format!(
            "ACX_UNRAR does not point to a file: {}",
            path.display()
        )));
    }

    for root in &env.winrar_roots {
        let candidates = [
            root.join("WinRAR").join(exe_name()),
            root.join("Programs").join("WinRAR").join(exe_name()),
        ];
        for candidate in candidates {
            if candidate.is_file() {
                return Ok(DiscoveredUnrar {
                    path: candidate,
                    source: UnrarSource::WinRARInstall,
                    bundled_version: None,
                });
            }
        }
    }

    for directory in &env.path_directories {
        let candidate = PathBuf::from(directory).join(exe_name());
        if candidate.is_file() {
            return Ok(DiscoveredUnrar {
                path: candidate,
                source: UnrarSource::Path,
                bundled_version: None,
            });
        }
    }

    for candidate in &env.user_specified {
        if candidate.is_file() {
            return Ok(DiscoveredUnrar {
                path: candidate.clone(),
                source: UnrarSource::UserSpecified,
                bundled_version: None,
            });
        }
    }

    Err(AcxError::EngineMissing(
        "RAR engine not found; repair the installation, add UnRAR to PATH, or set ACX_UNRAR"
            .to_string(),
    ))
}

fn exe_name() -> &'static str {
    if cfg!(windows) {
        "UnRAR.exe"
    } else {
        "unrar"
    }
}

#[derive(Default)]
struct BundledManifest {
    unrar_sha256: Option<String>,
    unrar_version: Option<String>,
}

/// Minimal JSON extraction for the W4-001 manifest.
///
/// The full schema is maintained by W4-001. Discovery only needs the UnRAR
/// version/hash, so parsing is intentionally limited and dependency-free.
fn read_bundled_manifest(env: &UnrarDiscoveryEnv) -> Result<Option<BundledManifest>> {
    let mut first_error = None;
    for root in &env.bundled_roots {
        let path = root.join("third_party").join("manifest.json");
        let bytes = match fs::read(&path) {
            Ok(bytes) => bytes,
            Err(error) if error.kind() == std::io::ErrorKind::NotFound => continue,
            Err(error) => {
                first_error.get_or_insert(AcxError::EngineIntegrity(format!(
                    "cannot read {}: {error}",
                    path.display()
                )));
                continue;
            }
        };
        let text = String::from_utf8(bytes)
            .map_err(|_| AcxError::EngineIntegrity(format!("{} is not UTF-8", path.display())))?;
        return Ok(Some(parse_bundled_manifest(&text, &path)?));
    }
    if let Some(error) = first_error {
        return Err(error);
    }
    Ok(None)
}

fn parse_bundled_manifest(text: &str, path: &Path) -> Result<BundledManifest> {
    let compact = compact_json(text);
    let component = find_json_object(&compact, "\"id\":\"unrar\"", path)?;
    let Some(component) = component else {
        return Ok(BundledManifest::default());
    };
    let version = json_string_field(&component, "version", path)?;
    let target = find_json_object(
        &component,
        "\"target\":\"third_party/unrar/UnRAR.exe\"",
        path,
    )?;
    let sha256 = target
        .as_deref()
        .map(|target| json_string_field(target, "sha256", path))
        .transpose()?
        .flatten();
    Ok(BundledManifest {
        unrar_sha256: sha256,
        unrar_version: version,
    })
}

/// Remove JSON whitespace outside string literals so field matching does not
/// depend on formatter settings. String contents are preserved unchanged.
fn compact_json(text: &str) -> String {
    let mut output = String::with_capacity(text.len());
    let mut in_string = false;
    let mut escaped = false;
    for character in text.chars() {
        if in_string {
            output.push(character);
            if escaped {
                escaped = false;
            } else if character == '\\' {
                escaped = true;
            } else if character == '"' {
                in_string = false;
            }
        } else if character == '"' {
            in_string = true;
            output.push(character);
        } else if !character.is_whitespace() {
            output.push(character);
        }
    }
    output
}

fn find_json_object(text: &str, needle: &str, path: &Path) -> Result<Option<String>> {
    let start = match text.find(needle) {
        Some(index) => index,
        None => return Ok(None),
    };
    let open = text[..start].rfind('{').ok_or_else(|| {
        AcxError::EngineIntegrity(format!("malformed manifest {}", path.display()))
    })?;
    let mut depth = 0usize;
    let mut in_string = false;
    let mut escaped = false;
    for (offset, character) in text[open..].char_indices() {
        if in_string {
            if escaped {
                escaped = false;
            } else if character == '\\' {
                escaped = true;
            } else if character == '"' {
                in_string = false;
            }
            continue;
        }
        match character {
            '"' => in_string = true,
            '{' => depth += 1,
            '}' => {
                depth -= 1;
                if depth == 0 {
                    return Ok(Some(text[open..open + offset + 1].to_string()));
                }
            }
            _ => {}
        }
    }
    Err(AcxError::EngineIntegrity(format!(
        "unterminated JSON object in {}",
        path.display()
    )))
}

fn json_string_field(object: &str, name: &str, path: &Path) -> Result<Option<String>> {
    let needle = format!("\"{name}\":\"");
    let start = match object.find(&needle) {
        Some(index) => index + needle.len(),
        None => return Ok(None),
    };
    let end = object[start..].find('"').ok_or_else(|| {
        AcxError::EngineIntegrity(format!("unterminated `{name}` in {}", path.display()))
    })?;
    Ok(Some(object[start..start + end].to_string()))
}

fn file_sha256(path: &Path) -> Result<String> {
    let bytes = fs::read(path)?;
    let digest = Sha256::digest(bytes);
    let mut output = String::with_capacity(digest.len() * 2);
    for byte in digest {
        use std::fmt::Write as _;
        let _ = write!(&mut output, "{byte:02x}");
    }
    Ok(output)
}

/// Build discovery inputs from the current process environment.
pub fn host_env() -> UnrarDiscoveryEnv {
    let mut bundled_roots = Vec::new();
    if let Ok(current) = env::current_exe() {
        if let Some(parent) = current.parent() {
            bundled_roots.push(parent.to_path_buf());
        }
    }
    if let Ok(current) = env::current_dir() {
        bundled_roots.push(current);
    }

    let mut winrar_roots = Vec::new();
    for variable in ["ProgramFiles", "ProgramFiles(x86)", "ProgramW6432"] {
        if let Some(root) = env::var_os(variable) {
            winrar_roots.push(PathBuf::from(root));
        }
    }
    if let Some(local) = env::var_os("LOCALAPPDATA") {
        winrar_roots.push(PathBuf::from(local));
    }

    let path_directories = env::var_os("PATH")
        .map(|paths| env::split_paths(&paths).map(OsString::from).collect())
        .unwrap_or_default();

    UnrarDiscoveryEnv {
        bundled_roots,
        environment_override: env::var_os("ACX_UNRAR"),
        user_specified: Vec::new(),
        winrar_roots,
        path_directories,
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn fixture(tag: &str) -> PathBuf {
        static NEXT_ID: std::sync::atomic::AtomicU64 = std::sync::atomic::AtomicU64::new(0);
        let id = NEXT_ID.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
        let mut dir = std::env::current_exe().expect("current exe");
        if dir.pop() {
            dir.pop();
        }
        dir.push("acx-test-tmp");
        dir.push(format!("acx-discovery-{tag}-{}-{id}", std::process::id()));
        fs::create_dir_all(dir.join("third_party/unrar")).expect("create fixture");
        dir
    }

    fn write_engine(root: &Path) -> PathBuf {
        let path = root.join("third_party/unrar").join(exe_name());
        fs::write(&path, b"fake-unrar").expect("write engine");
        path
    }

    fn write_manifest(root: &Path, sha: &str) {
        let json = format!(
            r#"{{
  "schema": "acx.third-party.manifest/v1",
  "components": [
    {{
      "id": "unrar",
      "version": "7.23",
      "install": {{
        "files": [
          {{
            "target": "third_party/unrar/UnRAR.exe",
            "sha256": "{sha}"
          }}
        ]
      }}
    }}
  ]
}}"#
        );
        fs::write(root.join("third_party/manifest.json"), json.as_bytes()).expect("write manifest");
    }

    #[test]
    fn bundled_engine_is_first_and_verified() {
        let root = fixture("bundled");
        let engine = write_engine(&root);
        let expected = file_sha256(&engine).expect("hash");
        write_manifest(&root, &expected);
        let env = UnrarDiscoveryEnv {
            bundled_roots: vec![root.clone()],
            environment_override: Some(OsString::from("/does/not/exist")),
            ..Default::default()
        };
        let found = discover_unrar_with(&env).expect("bundled discovery");
        assert_eq!(found.source, UnrarSource::Bundled);
        assert_eq!(found.bundled_version.as_deref(), Some("7.23"));
        let _ = fs::remove_dir_all(root);
    }

    #[test]
    fn bundled_hash_mismatch_is_hard_failure() {
        let root = fixture("tampered");
        let _engine = write_engine(&root);
        write_manifest(&root, &"0".repeat(64));
        let other = fixture("fallback");
        let fallback = write_engine(&other);
        let env = UnrarDiscoveryEnv {
            bundled_roots: vec![root.clone()],
            environment_override: Some(fallback.clone().into_os_string()),
            ..Default::default()
        };
        assert!(matches!(
            discover_unrar_with(&env),
            Err(AcxError::EngineIntegrity(_))
        ));
        let _ = fs::remove_dir_all(root);
        let _ = fs::remove_dir_all(other);
    }

    #[test]
    fn environment_override_precedes_user_install_and_path() {
        let root = fixture("env");
        let engine = write_engine(&root);
        let env = UnrarDiscoveryEnv {
            bundled_roots: vec![fixture("empty")],
            environment_override: Some(engine.clone().into_os_string()),
            user_specified: vec![PathBuf::from("/does/not/exist")],
            ..Default::default()
        };
        let found = discover_unrar_with(&env).expect("env discovery");
        assert_eq!(found.source, UnrarSource::EnvironmentOverride);
        assert_eq!(found.path, engine);
        let _ = fs::remove_dir_all(root);
    }

    #[test]
    fn user_specified_is_used_after_auto_sources() {
        let root = fixture("user");
        let engine = write_engine(&root);
        let env = UnrarDiscoveryEnv {
            user_specified: vec![engine.clone()],
            ..Default::default()
        };
        let found = discover_unrar_with(&env).expect("user discovery");
        assert_eq!(found.source, UnrarSource::UserSpecified);
        assert_eq!(found.path, engine);
        let _ = fs::remove_dir_all(root);
    }

    #[test]
    fn winrar_install_precedes_path() {
        let root = fixture("winrar");
        fs::create_dir_all(root.join("WinRAR")).expect("create WinRAR");
        let engine = root.join("WinRAR").join(exe_name());
        fs::write(&engine, b"fake").expect("write engine");
        let env = UnrarDiscoveryEnv {
            winrar_roots: vec![root.clone()],
            path_directories: vec![OsString::from("/does/not/exist")],
            ..Default::default()
        };
        let found = discover_unrar_with(&env).expect("WinRAR discovery");
        assert_eq!(found.source, UnrarSource::WinRARInstall);
        assert_eq!(found.path, engine);
        let _ = fs::remove_dir_all(root);
    }

    #[test]
    fn path_is_last_resort() {
        let root = fixture("path");
        let engine = write_engine(&root);
        let env = UnrarDiscoveryEnv {
            path_directories: vec![root.join("third_party/unrar").into_os_string()],
            ..Default::default()
        };
        let found = discover_unrar_with(&env).expect("PATH discovery");
        assert_eq!(found.source, UnrarSource::Path);
        assert_eq!(found.path, engine);
        let _ = fs::remove_dir_all(root);
    }

    #[test]
    fn missing_engine_is_engine_missing_not_archive_error() {
        let env = UnrarDiscoveryEnv {
            bundled_roots: vec![fixture("missing")],
            ..Default::default()
        };
        assert!(matches!(
            discover_unrar_with(&env),
            Err(AcxError::EngineMissing(_))
        ));
    }
}
