# ADR-001: Modular Monolith Architecture

- **Status**: Accepted
- **Date**: 2026-12-02
- **Context**: ShipFlow spans 24+ admin modules, customer portal, super admin portal, and mobile sync, all sharing tightly coupled transactional invariants (booking -> AWB -> tracking -> invoice; manifest -> dispatch -> receiving; delivery -> POD -> COD).
- **Decision**: Build a single ASP.NET Core (`.NET 10`) Modular Monolith (`ShipFlow.sln`) with strict internal module boundaries and in-process interfaces/domain events.
- **Consequences**: Strong SQL Server ACID transactions across state transitions and financial entries, simple local/IIS/cloud deployment, fast refactoring, and clean extraction path if any module later needs independent scaling.
