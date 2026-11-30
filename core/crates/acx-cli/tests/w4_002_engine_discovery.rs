// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

//! W4-002 discovery and CPU-fallback integration coverage.

use std::fs;
use std::path::{Path, PathBuf};
use std::process::Command;
use std::sync::atomic::{AtomicU64, Ordering};

const PASSWORD: &str = "P@ssw0rd123";

fn acx_binary() -> PathBuf {
    PathBuf::from(env!("CARGO_BIN_EXE_acx"))
}

fn scratch(tag: &str) -> PathBuf {
    static NEXT_ID: AtomicU64 = AtomicU64::new(0);
    let id = NEXT_ID.fetch_add(1, Ordering::Relaxed);
    let mut dir = std::env::current_exe().expect("current exe");
    if dir.pop() {
        dir.pop();
    }
    dir.push("acx-test-tmp");
    dir.push(format!("acx-w4-002-{tag}-{}-{id}", std::process::id()));
    fs::create_dir_all(&dir).expect("create scratch");
    dir
}

fn write(path: &Path, bytes: &[u8]) {
    fs::write(path, bytes).unwrap_or_else(|error| panic!("write {}: {error}", path.display()));
}

fn local_rar() -> Option<PathBuf> {
    let unrar = std::env::var_os("ACX_UNRAR")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Program Files\WinRAR\UnRAR.exe"));
    let rar = unrar.parent()?.join("Rar.exe");
    rar.is_file().then_some(rar)
}

fn create_encrypted_rar(rar: &Path, archive: &Path, file: &Path) -> bool {
    let output = Command::new(rar)
        .args(["a", "-ep1", "-p"])
        .arg(archive)
        .arg(file)
        .output()
        .expect("run Rar.exe");
    if output.status.success() {
        return true;
    }
    eprintln!(
        "skipping RAR fixture: Rar.exe failed: {}",
        String::from_utf8_lossy(&output.stderr)
    );
    false
}

/// ZIP dictionary recovery must remain a pure CPU path when RAR discovery is
/// forced to fail. No hashcat/GPU code exists in this project.
#[test]
fn zip_dictionary_still_hits_with_missing_rar_engine() {
    let dir = scratch("zip-fallback");
    let zip = dir.join("secure.zip");
    let dict = dir.join("dict.txt");

    {
        let file = fs::File::create(&zip).expect("create zip");
        let mut writer = zip::ZipWriter::new(file);
        let options: zip::write::FileOptions<'_, '_, zip::write::ExtendedFileOptions> =
            zip::write::FileOptions::default()
                .compression_method(zip::CompressionMethod::Stored)
                .with_aes_encryption(zip::AesMode::Aes256, PASSWORD);
        writer.start_file("hello.txt", options).expect("start file");
        use std::io::Write as _;
        writer
            .write_all(b"authorized recovery fixture")
            .expect("write file");
        writer.finish().expect("finish zip");
    }
    write(&dict, format!("wrong\n{PASSWORD}\n").as_bytes());

    let output = Command::new(acx_binary())
        .env("ACX_UNRAR", dir.join("does-not-exist.exe"))
        .args(["-f"])
        .arg(&zip)
        .args(["-m", "dict", "-d"])
        .arg(&dict)
        .args(["-t", "1", "--report-stats"])
        .output()
        .expect("run acx");
    let stdout = String::from_utf8_lossy(&output.stdout);

    assert_eq!(output.status.code(), Some(0), "stdout: {stdout}");
    assert!(stdout.contains("FOUND:"), "stdout: {stdout}");

    let _ = fs::remove_dir_all(dir);
}

/// With UnRAR forced to a non-file, RAR must fail as an engine problem rather
/// than reporting "not found" as if every candidate were tested.
#[test]
fn rar_reports_engine_missing_not_password_not_found() {
    let Some(rar) = local_rar() else {
        eprintln!("skipping RAR engine-missing test: Rar.exe not found");
        return;
    };
    let dir = scratch("rar-engine-missing");
    let file = dir.join("hello.txt");
    let archive = dir.join("secure.rar");
    let dict = dir.join("dict.txt");
    write(&file, b"authorized recovery fixture");
    write(&dict, format!("wrong\n{PASSWORD}\n").as_bytes());
    if !create_encrypted_rar(&rar, &archive, &file) {
        let _ = fs::remove_dir_all(dir);
        return;
    }

    let output = Command::new(acx_binary())
        .env("ACX_UNRAR", dir.join("does-not-exist.exe"))
        .args(["-f"])
        .arg(&archive)
        .args(["-m", "dict", "-d"])
        .arg(&dict)
        .args(["-t", "1"])
        .output()
        .expect("run acx");
    let stdout = String::from_utf8_lossy(&output.stdout);
    let stderr = String::from_utf8_lossy(&output.stderr);

    assert_eq!(output.status.code(), Some(3), "stderr: {stderr}");
    assert!(!stdout.contains("FOUND:"), "stdout: {stdout}");
    assert!(
        stderr.contains("RAR engine missing") || stderr.contains("ACX_UNRAR does not point"),
        "stderr: {stderr}"
    );

    let _ = fs::remove_dir_all(dir);
}
