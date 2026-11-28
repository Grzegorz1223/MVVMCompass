# Changelog

## 1.3.1

- Added typed ViewModel confirmations with `ConfirmationRequest`, cancellation tied to navigation and model lifetime, and a presenter hook for isolated tests. Navigation-authorized guards can confirm for retained hidden screens during bulk removal and root changes.
- Release window alert reservations when their root is removed or the window closes. Late native answers and failures cannot release a replacement root's active alert.
- Added `RetryInitializationAsync` to repeat a window's original root selection after failures that leave no owned root. Documented the required committed-root recovery option and the lack of a built-in popup confirmation presenter.
- Made package minimums explicit as inclusive ranges with no upper bound. MAUI Controls 11.0.10, Community Toolkit 17.0.0, MVVM Toolkit 8.4.2 and xUnit 4.0.3 remain the current stable versions; updated Microsoft.Testing.Platform.MSBuild to 2.5.3 and refreshed lock files.
- Added native guard coverage, iOS scene configuration, and trimming-safe sample bindings for NativeAOT.

## 1.3.0

- Moved Core, MAUI, tests and the sample to .NET 11, with SDK and workload set 11.0.100 and C# 15. Core targets `net11.0`; MAUI targets `net11.0` and `net11.0-android`. Applications targeting .NET 10 should remain on MVVMCompass 1.2.1.
- Updated MAUI Controls from 10.0.130 to 11.0.10 and Community Toolkit from 16.0.0 to 17.0.0. Aligned the sample and refreshed dependency lock files. MVVM Toolkit remains at 8.4.2.
- Raised the Android minimum from API 23 to API 24 (Android 7.0), matching MAUI 11 and Toolkit 17. Mac Catalyst applications require 17.0 (macOS 14); iOS 15.0 and Windows 10 version 1809 remain the minimums for those platforms.
- Preserved the MVVMCompass API. MAUI view types additionally inherit `ISafeAreaElement` from MAUI 11; refreshed the API baseline and updated tap-delivery test helpers to use MAUI's public API.
- Use standard package compatibility validation, allowing platform-specific additions such as Android's generated `Resource` type while checking shared APIs for compatibility.
- Applications must update target frameworks and direct MAUI/Toolkit references together. Review the [Toolkit 17 migration notes](https://github.com/CommunityToolkit/Maui/releases/tag/17.0.0) for its platform requirements and control behavior changes.

## 1.2.1

- Updated MAUI Controls from 10.0.120 to 10.0.130 and Community Toolkit from 15.0.1 to 16.0.0, the latest stable releases compatible with .NET 10 as of 2026-11-11. Aligned the sample and refreshed dependency lock files.
- Updated test dependencies to xUnit MTP v2 4.0.3. MVVM Toolkit remains at 8.4.2 and Microsoft.Testing.Platform.MSBuild at 2.5.2, their latest stable versions.
- Kept the .NET 10 target frameworks and existing MVVMCompass API. Applications with direct MAUI or Toolkit references must raise them to at least the new dependency versions.
- Adapted popup integration to Toolkit 16 so rejected guards, guard failures and native dismissal vetoes preserve the live popup and remain retryable. Root and window teardown retain inner-to-outer cleanup ordering when Toolkit reports popup removal independently.
- Community Toolkit 16 changes popup defaults and dismissal behavior: styles can now supply previously local defaults, unset popup backgrounds follow the theme, and removal through navigation completes popup waits. Applications using Toolkit controls should review its [16.0.0 migration notes](https://github.com/CommunityToolkit/Maui/releases/tag/16.0.0), including popup cancellation and Android modal insets.

## 1.2.0

- Added opt-in eager tab initialization, detail navigation above tabs, and retained tab-switch compatibility callbacks, preserving existing tab and flyout defaults.
- Added public tab metadata, independent activity indicators, custom tab rows, body rails, and body-row overlays. Retained destination root views are available as read-only metadata and cleared when released.
- Added an optional body control template and detail margin for application-owned framing around retained tab and flyout content. Headers, footers and full-container overlays stay outside the frame; removing the template preserves retained state.
- Reduced tab activity updates to metadata changes without navigation layout reconciliation. Tab input availability remains separate from model navigation guards.
- Added view navigation callbacks that wait for native attachment. Covered compatibility tabs preserve undelivered activation until return and attachment, without repeating model activation or already delivered callbacks.
- Completed view and selection notifications for Back, Back-to-root, tab removal, reset, list replacement and failed-switch recovery, including outgoing cleanup failures. Parent selection updates precede view callbacks when restoring retained details.
- Added raw Toolkit popup and alert helpers, plus explicit-window APIs for covered containers and inactive-tab notifications.
- Balanced modal observers across actual dismissal, root replacement and window closure, keeping popup observation separate from view navigation. Cancelling a result wait does not dismiss visible UI, and pending requests cannot cross into a replacement root.
- Added `ModalPresentationBusyException` for overlapping window-level presentations; registered nested popups retain their existing behavior.
- Rejected raw view popup requests from navigation callbacks before UI dispatch, preventing a wait on the navigation operation's own lock.
- Preserved borrowed models when rejecting or closing untracked popups and when cleaning up modals. Preparation releases only its owned candidate; screen and popup factories reject models already owned by another entry, popup or parent. Root/window teardown retains cleanup of its own popup sessions.
- Added configure-before-open window APIs and a result with the created window and asynchronous closure/cleanup completion.
- Added `ViewModelBase.ConstructWithParent(parent, create)` for synchronous parent-aware construction without navigation entries, DI scopes or implicit lifetime ownership.
- Added runtime Type registration with constructor-preservation annotations; unowned navigator resolution now fails immediately with migration guidance.
- Added opt-in per-window fallback content after committed root installation/activation failure; preparation and cleanup-only failures preserve the appropriate live root.
- Unified registration, content navigation, popups, model cleanup and window teardown under one ownership path, removing the internal native-page navigation engine, locator and retained-container adapters while preserving public API compatibility.
- Renamed shared tab and container layout partials from Desktop to Layout to reflect their use on all supported platforms.
- Updated library dependencies to MAUI Controls 10.0.120, Community Toolkit 15.0.1 and MVVM Toolkit 8.4.2, matching the sample and DentalBee 3. Updated test dependencies to xUnit MTP v2 4.0.2 and Microsoft.Testing.Platform.MSBuild 2.5.2.
- Updated the sample to use public APIs, added shared-history, compact-panel and modal-depth examples, and moved native smoke fixtures to a separate friend assembly.
- Migrated cleanup tests to the current API, retired coverage for removed internal contracts, and added regression coverage for framing, tab lifecycle and popup dispatch.
- Updated the desktop migration guide and removed workload-set pins from the repository and sample-bundle SDK files. The Windows helper records the installed toolchain without installing workloads.

## 1.1.0

- Added asynchronous initial-root selection, customizable startup and failure content, and coordinated application-owned root transitions.
- Improved toolbar stability, inherited appearance and geometry, icon sizing, and compact layouts.
- Improved flyout selection, input and focus handling, retained navigation, and guarded dismissal.
- Kept runtime loading under application control, with typed templates, inherited backdrops, and overlapping loading scopes. Navigation does not start a loader.
- Added deferred typed popup requests with origin validation, optional deduplication, cancellation outcomes, and reliable cleanup.
- Extended shared navigation and lifecycle fixes to tabs, and added tab-bar padding, item spacing, and scrollbar configuration for all four edges.

## 1.0.0 Initial Release
