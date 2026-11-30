// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

//! ArchCracker core: archive preflight, ZIP sessions, dictionary candidates,
//! and the multi-threaded password scheduler.

pub mod archive;
pub mod attack;
pub mod batch;
pub mod candidates;
pub mod checkpoint;
pub mod encoding;
pub mod engines;
pub mod error;
pub mod estimate;
pub mod job;
pub mod scheduler;

pub use error::{AcxError, Result};

/// Crate version from Cargo metadata.
pub const VERSION: &str = env!("CARGO_PKG_VERSION");

/// Build identifier injected by the release script; `local-dev` for ordinary builds.
pub const BUILD_ID: &str = env!("ACX_BUILD_ID");

/// Version with build provenance, e.g. `0.1.0+build-id`.
pub const VERSION_FULL: &str = concat!(env!("CARGO_PKG_VERSION"), "+", env!("ACX_BUILD_ID"));

/// Human-readable product name.
pub const PRODUCT: &str = "ArchCracker";

/// Return a version string with build provenance, e.g. `ArchCracker 0.1.0+build-id`.
pub fn version_string() -> String {
    format!("{PRODUCT} {VERSION_FULL}")
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn version_is_not_empty() {
        assert!(!VERSION.is_empty());
        assert!(!BUILD_ID.is_empty());
        assert!(version_string().contains(PRODUCT));
        assert!(version_string().contains(BUILD_ID));
    }
}
