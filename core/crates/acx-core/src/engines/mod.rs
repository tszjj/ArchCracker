// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

//! Engine boundaries.
//!
//! `external` owns user-installed process engines (currently UnRAR). Keeping
//! this separate from archive parsing makes the licensing boundary auditable.
//! `discovery` implements the deterministic W4-002 order without adding
//! hashcat support.

pub mod discovery;
pub mod external;

pub use discovery::{
    discover_unrar_with, host_env, DiscoveredUnrar, UnrarDiscoveryEnv, UnrarSource,
};
pub use external::{encode_password, find_unrar, run, ExternalOutput, DEFAULT_TIMEOUT};
