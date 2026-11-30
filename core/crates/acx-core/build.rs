// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

fn main() {
    let build_id = std::env::var("ACX_BUILD_ID")
        .unwrap_or_else(|_| "local-dev".to_string())
        .trim()
        .to_string();
    let build_id = if build_id.is_empty() {
        "local-dev".to_string()
    } else {
        build_id
    };

    println!("cargo:rustc-env=ACX_BUILD_ID={build_id}");
    println!("cargo:rerun-if-env-changed=ACX_BUILD_ID");
}
