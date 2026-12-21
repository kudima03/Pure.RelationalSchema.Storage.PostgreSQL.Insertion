# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

All `dotnet` commands must be run from the `./src` directory.

```bash
dotnet restore
dotnet build --no-restore -warnaserror
dotnet format --verify-no-changes             # check code style (CI enforces this)
dotnet format                                 # auto-fix code style
dotnet test --no-build --verbosity normal     # run integration tests (requires Docker for Testcontainers)
dotnet pack --configuration Release -p:Version=<version> --output .
```

CI additionally passes `-p:AssemblyVersion` (pinned to the major) and `-p:FileVersion`; see `.github/workflows/publish-nuget.yml`.

## Architecture

This is the **insertion (write)** part of the PostgreSQL storage implementation for the Pure relational schema ecosystem. It has no public abstractions of its own — it provides one public decorator that implements `IPostgreSqlStoredSchemaDataSet` (from `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions`). Creating tables and reading rows live in the sibling packages `Pure.RelationalSchema.Storage.PostgreSQL.Creation` and `Pure.RelationalSchema.Storage.PostgreSQL.Querying`, which this package does not depend on. There is no deletion code in this ecosystem yet.

**Dependencies:** `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` is the only package from this family that is referenced, and it provides `IPostgreSqlStoredSchemaDataSet`. The decorator never reads the wrapped dataset to insert; it only delegates to it afterwards. There is no dependency on `Querying` or `Creation`, at runtime or in tests.

**Key relationships:**

- `PostgreSqlStoredSchemaDataSetWithInsertedRows` (public) wraps an `IPostgreSqlStoredSchemaDataSet` and rows grouped by `ITable`. It exposes **only the tables present in the supplied groupings**, and passes `Connection` and `Schema` through from the wrapped dataset. Groupings run in the given order: the constructor merges only **adjacent** groupings of the same table (compared by `TableHash` bytes, through the internal `MergedAdjacentGroupings<TElement>`, the same type as in Updating) into one run, whose rows are the concatenation of its groupings' rows, so they go into one `INSERT` (all or nothing). Groupings separated by another table stay separate runs, because merging them at the first grouping's position broke foreign keys (`[Child, Parent, Child']` with `Child'` referencing `Parent` failed with 23503). `Keys`, `Values`, `Count` and enumeration list one entry per run, in the given order, so a table can repeat. The indexer, `ContainsKey` and `TryGetValue` use an `OrderedDictionary` keyed by `TableHash`, built through a `Pure.Collections.Generic` `Lookup` over the runs: a table with one run maps to that run's dataset (the same instance as in `Values`), a table with several runs to an internal `PostgreSqlStoredTableDataSetWithInsertedRuns`, which runs each of that table's runs in order (each at most once, through the runs' internal `Inserted`/`InsertAsync`) and then delegates to the wrapped dataset; it does not run other tables' runs in between. `Equals`, `GetHashCode` and `ToString` throw `NotSupportedException` explicitly.
- `PostgreSqlStoredTableDataSetWithInsertedRows` (internal) is the per-table decorator. On first access of any member it lazily runs `INSERT INTO` once with the rows exactly as supplied, then delegates every member to the wrapped `IStoredTableDataSet`. The synchronous members (`TableSchema`, `ElementType`, `Expression`, `Provider`, `GetEnumerator`) run it with `ExecuteNonQuery`. `GetAsyncEnumerator` runs it on the first `MoveNextAsync` with `DbCommand.ExecuteNonQueryAsync(token)` when the connection is a `DbConnection` (synchronously otherwise, as `RowsAsyncEnumerable` in Querying does), then delegates to the wrapped `GetAsyncEnumerator(token)`, so the token cancels the statement. "At most once per instance" is a `SemaphoreSlim` (used from both paths) and a `_inserted` flag set only after a run succeeds: a run that fails or is cancelled is not recorded, and the next read runs the statement again (a single `INSERT` is atomic, so a failed one wrote nothing). The semaphore is never disposed (its wait handle is never created), hence the `CA1001` suppression. `Equals`, `GetHashCode` and `ToString` throw `NotSupportedException` explicitly, and a private `PrintMembers` replaces the generated one (which reads the members and so would run the `INSERT`); the members that run it carry `[DebuggerBrowsable(DebuggerBrowsableState.Never)]`. The public dataset also has a throwing private `PrintMembers`. Commands are disposed (`using` / `await using`). Rows are not de-duplicated and existing rows are not skipped: uniqueness is the schema's job (unique indexes). Skipping existing rows was removed because it re-read the whole table through the wrapped provider on every insert, and a SQL-translating provider (Querying 0.6.0+) rejects the `RowHash` projection with `NotSupportedException`.
- `InsertStatement` and `TrimmedHash` are **internal**. The SQL is composed as an `IString` value using `Pure.Primitives.String.Operations` combinators.
- The caller owns the `IDbConnection`. It is shared with every other dataset using it, so no type here may dispose it.
- `InsertStatement` aligns every row's values with the statement's column list by column, not by position. The column list is the distinct `HexString(ColumnHash)` of every cell key of every row, in first-seen order; each row's cells are indexed by the same string and written in column-list order, so rows may enumerate `Cells` in different orders. A row without a cell for a listed column gets `DEFAULT` (a not-null violation on tables made by Creation, which have no defaults); a row with two cells for one column makes `ToDictionary` throw `ArgumentException` before anything is sent. Columns are matched by the hash text because `IColumn` implementations throw from `GetHashCode`, and the row's own dictionary is not used for lookups because its comparer is the caller's.
- `InsertStatement` writes each value as `E'...'` with backslashes and single quotes doubled, so the result does not depend on `standard_conforming_strings`. `IDbCommand` parameters are not used on purpose: without a provider-specific type, Npgsql sends strings as `text`, which PostgreSQL will not assign to boolean/integer/timestamp/bytea columns, whereas an untyped literal is converted to the column type. The escaping is inlined rather than a separate `IString` type: tests go through the public API only (no `InternalsVisibleTo`), so another type's `GetEnumerator` boilerplate would be uncovered and line coverage on `main` is close to the 89% gate.

**Naming convention:** the tables must already exist with hash-based names. Schema, table and column identifiers are the first 63 characters (PostgreSQL's identifier limit) of `HexString` over `SchemaHash` / `TableHash` / `ColumnHash` from `Pure.RelationalSchema.HashCodes`. This convention must match the Creation and Querying packages, since it is the only contract between them and this one. `TrimmedHash` is deliberately duplicated in each repo rather than shared.

**Testing:** Integration tests use `Testcontainers.PostgreSql` to spin up a real PostgreSQL instance. `DatabaseFixture` creates the hash-named schema and tables with raw SQL (no indexes or foreign keys), using the same hash identifiers the library writes to. The wrapped dataset is the in-memory `Fakes/FakeStoredSchemaDataSet`, keyed by `TableHash` because `Table.GetHashCode()` throws. Inserts are observed with `SELECT count(*)` against the hashed table (`DatabaseFixture.RowCount`), not by enumerating the decorator, whose enumeration passes through to the fake. `DatabaseFixture.Values` reads one column back as text, in stored order. Rows with a chosen cell order are built with `OrderedDictionary` (the tests' `RowOf` helper), which enumerates in source order, unlike `Dictionary`, which is frozen and enumerates in its own order. Both reject duplicate keys (`ArgumentException`), so a row with two cells for one column is built with `Fakes/ListedCells` (the `ListedRowOf` helper), which enumerates the cells exactly as listed; that way the test reaches `InsertStatement`'s `ToDictionary`. `PostgreSqlStoredSchemaDataSetWithInsertedRowsEqualityTests` needs no database: it covers the throwing `Equals`, `GetHashCode` and `ToString`. `PostgreSqlStoredSchemaDataSetWithInsertedRowsObjectMethodsTests` checks against the database that `Equals`, `GetHashCode`, `ToString` and `PrintMembers` (by reflection) of both the public dataset and a table dataset throw without inserting a row, and pins the debugger attributes, for a table with one run and for one with several. `PostgreSqlStoredSchemaDataSetWithInsertedRowsForeignKeyTests` creates its own parent and child tables with a real foreign key (raw SQL, own schema) to check the given order of separated groupings. These two classes share one container per class (`IClassFixture<DatabaseFixture>`; the foreign key tests truncate their tables in the constructor) instead of one per test, because under Stryker every test's container multiplies with the concurrent test runners and the CI job was killed (exit 143) with one container per test. The decorator is lazy, so touch a member first to trigger the insert. Cancellation is tested by holding `DatabaseFixture.LockedTable` (an `ACCESS EXCLUSIVE` lock from an unpooled second connection) so the `INSERT` waits until the token cancels it; `Fakes/NonDbConnection` covers the synchronous fallback of the async path. `Fakes/ConnectionWithTrackedCommands` keeps every command it creates, so a test can check that the command was disposed (executing it again throws `ObjectDisposedException`). On stored datasets use `.AsEnumerable()` with `Assert.Empty` / `Assert.Single`, because the bare overloads are ambiguous between `IEnumerable` and `IAsyncEnumerable`. CI runs mutation testing via `dotnet-stryker` at `Complete` level with a 58% break threshold and requires >=89% line coverage (warning at 99%).

**CI style check:** the `Code style check by csharpier` step in `.github/workflows/build-and-test.yml` is commented out on purpose. csharpier wants `) { }` on one line for chained constructors with an empty body, while `dotnet format` (IDE0055 with `csharp_new_line_before_open_brace = all`) wants `{ }` on its own line, so both cannot pass on `PostgreSqlStoredSchemaDataSetWithInsertedRows.cs` and `InsertStatement.cs`. `dotnet format` is the authoritative check.

**Multi-targeting:** net8.0, net9.0, net10.0, net11.0 (tests run on net11.0). `IsAotCompatible` is `true` and the build must stay free of IL2026/IL3050 warnings. Do not use `AsQueryable()` (annotated as trim/AOT-unsafe); call `Queryable.Select(dataSet, ...)` explicitly, which also avoids the `IEnumerable`/`IAsyncEnumerable` overload ambiguity.

**Package validation:** `EnablePackageValidation = true` with `PackageValidationBaselineVersion` set to the last published version (`0.1.0-preview.1.1.2`). Breaking API changes fail the build; bump the baseline after each release.

**Publishing:** triggered by pushing a semver tag matching `*.*.*`. The tag name becomes the `PackageVersion`. Packages are published to both GitHub Packages and NuGet.org.

## Code Style

Enforced via `.editorconfig` and `dotnet format --verify-no-changes` in CI:

- No `var` — always use explicit types
- No expression-bodied methods or constructors — properties, indexers, accessors, and lambdas may be expression-bodied
- File-scoped namespace declarations
- Private fields prefixed with `_` (underscore camelCase)
- No non-private instance fields
- `using` directives outside the namespace, System directives sorted first
- Max line length: 90 characters
- Braces on new lines (`csharp_new_line_before_open_brace = all`)
- No implicit object creation (`new()` without type) when the type is apparent

## Commit Messages

Do not mention Claude or AI assistance in commit messages.
