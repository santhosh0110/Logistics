# Development Environment Setup — ShipFlow

**Document ID**: `DOC-DEV-002`  
**Last Updated**: 2026-12-02  

---

## 1. Verified Workstation Baseline (Phase 0)
- **OS**: Windows
- **.NET SDK**: `10.0.404` (plus `8.0.x` and `9.0.x`), `Microsoft.Maui.Sdk`, `Microsoft.Android.Sdk.Windows`, `Microsoft.iOS.*` packs
- **Node.js / npm**: `v22.14.0` / `10.8.2`
- **Git**: `2.47.1.windows.1` (Repo initialized at `s:\SanthoshGandhi M\Logistics App\Logistics`)
- **Database**: Microsoft SQL Server 2022 (`MSSQL16.MSSQLSERVER`), `sqlcmd 15.0.1300.359`
- **Android**: Android Studio, Android OpenJDK, Android SDK (`android-33`, `android-34`, `adb 34.0.5`, `emulator.exe`)

---

## 2. Pre-Phase 6 Checklist (Backend + Web)
1. **Open Active Workspace**: Open `s:\SanthoshGandhi M\Logistics App\Logistics` in the IDE so terminal commands run in the repository root.
2. **Verify SQL Server Connection**:
   - Confirm `MSSQLSERVER` Windows service is running (`services.msc` or `Get-Service *SQL*`).
   - Test connectivity using `sqlcmd -S localhost -E -Q "SELECT @@VERSION"` (or named instance / SQL Auth credentials stored via `dotnet user-secrets`, never committed to Git).
3. **Verify .NET Build Path**:
   - If running in a restricted shell where `%USERPROFILE%\.dotnet` is read-only, set `DOTNET_CLI_HOME` to a writable workspace/temp path.

---

## 3. Pre-Phase 10 Checklist (.NET MAUI Android)
1. Verify JDK 17+ (e.g., Android Studio's embedded JBR/OpenJDK or Microsoft Build of OpenJDK 17/21) is selected for `.NET 10` Android builds (`JavaSdkDirectory`).
2. Ensure an Android Emulator AVD (API 33/34+) is created in Android Studio Device Manager or a USB/Wi-Fi physical Android device is connected via `adb devices`.
