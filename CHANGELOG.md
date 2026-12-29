# Changelog

All notable changes to `Pure.RelationalSchema.Storage.PostgreSQL.Insertion` are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0-preview.2.0.1] - 2026-12-29

### Fixed

- Building the `INSERT` statement now computes the hash of a column once per column instead of twice for every cell of every row, and enumerates the supplied rows once per statement, so a lazy sequence of rows is no longer computed again. The statement text and the public API are unchanged. (#55)

## [0.1.0-preview.2.0.0] - 2026-12-21

### Changed

- **Breaking:** updated `Pure.RelationalSchema.HashCodes` to 4.0.0, which brings `Pure.HashCodes` 3.0.0 and changes every hash value. The schema, table and column names this package writes to are derived from these hashes, so they change too: use it with `Pure.RelationalSchema.Storage.PostgreSQL.Creation` and `Pure.RelationalSchema.Storage.PostgreSQL.Querying` versions built on the same hashes, and rename existing databases once with `Pure.RelationalSchema.Storage.PostgreSQL.Migration` (kudima03/Pure.RelationalSchema.Storage.PostgreSQL.Migration#31). Persisted hashes must be recomputed.
- **Breaking:** `Equals` now throws `NotSupportedException` on `PostgreSqlStoredSchemaDataSetWithInsertedRows`, as `GetHashCode` and `ToString` already did. This also affects `==` and `!=` between two different instances, `x == null` on a non-null variable (use `x is null` instead), and APIs that call `Equals` internally, such as `List<T>.Contains`.
- **Breaking:** reading a table that is not in the supplied groupings through the indexer now throws `KeyNotFoundException` instead of `NotSupportedException`, because of `Pure.Collections.Generic` 0.1.0-preview.4.0.0.
- **Breaking:** `Equals`, `GetHashCode` and `ToString` of the table datasets returned by `PostgreSqlStoredSchemaDataSetWithInsertedRows` (its indexer, `Values`, `TryGetValue` and enumeration) now throw `NotSupportedException`, as they do on `PostgreSqlStoredSchemaDataSetWithInsertedRows`. Before, `ToString` ran the `INSERT`, `Equals` returned `true` only for the same instance, and `GetHashCode` depended on the wrapped dataset.
- Updated `Pure.Collections.Generic` to 0.1.0-preview.4.0.0, `Pure.Primitives` to 4.1.0, `Pure.Primitives.String.Operations` to 2.0.0, `Pure.RelationalSchema.Storage` to 0.1.0-preview.9.0.0 and `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` to 0.1.0-preview.0.2.1.

### Fixed

- Calling `ToString` on a table dataset of `PostgreSqlStoredSchemaDataSetWithInsertedRows`, directly or through logging or string interpolation, or inspecting one in the debugger, no longer inserts its rows.
- Adjacent groupings of the same table are now merged into one entry: their rows are inserted with one `INSERT`, in the order the groupings and their rows are given, so either all of them are stored or none is. Groupings of a table separated by a grouping of another table stay separate entries with one `INSERT` each, so reading the entries in turn still inserts the rows in the given order, and a later grouping may reference rows of a grouping of another table between them (foreign keys). `Keys`, `Values`, `Count` and enumeration list one entry per run of adjacent groupings. The indexer, `ContainsKey` and `TryGetValue` now work when a table has several groupings: for a table with several entries, the indexer returns a table dataset that inserts the rows of all of them, in the given order. Before, `Count`, the indexer, `ContainsKey` and `TryGetValue` threw `NotSupportedException`, while `Keys`, `Values` and enumeration listed the table once per grouping and ran one `INSERT` for each; with `Pure.Collections.Generic` 0.1.0-preview.4.0.0 every member would have thrown `ArgumentException` and nothing would have been inserted.

## [0.1.0-preview.1.1.2] - 2026-12-13

### Fixed

- Cell values are now written to the column each cell is keyed by. Before, the values of a row were written in the order its `Cells` enumerate them, while the column list followed the order in which columns were first seen, so a row that listed its cells in another order than an earlier row of the same table had its values stored in the wrong columns, without an error when the column types accepted them.

### Changed

- A row without a cell for a column that another row of the same grouping has a cell for is now written with `DEFAULT` for that column. On tables created by `Pure.RelationalSchema.Storage.PostgreSQL.Creation` the insert still fails, now with a not-null violation (`23502`) instead of `VALUES lists must all be the same length` (`42601`).
- A row with two cells for the same column now throws `ArgumentException` before the statement is sent, instead of being rejected by PostgreSQL (`42601`).

## [0.1.0-preview.1.1.1] - 2026-12-10

### Fixed

- Enumerating an inserting table dataset asynchronously (`GetAsyncEnumerator`) now runs the `INSERT` asynchronously, honouring the cancellation token, when the connection is a `DbConnection`; other connections still run it synchronously. The synchronous members are unchanged. No public API changes.
- The `INSERT` runs at most once per dataset, whichever member reads it first. A run that fails or is cancelled is not recorded, so the next read runs it again.

## [0.1.0-preview.1.1.0] - 2026-11-11

### Added

- Added the `net11.0` target framework alongside `net8.0`, `net9.0` and `net10.0`. No public API changes.

### Changed

- Updated the `Pure.Collections.Generic`, `Pure.Primitives`, `Pure.Primitives.Abstractions`, `Pure.Primitives.String.Operations`, `Pure.RelationalSchema.HashCodes`, `Pure.RelationalSchema.Storage` and `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions` dependencies to their .NET 11 releases.

## [0.1.0-preview.1.0.0] - 2026-10-26

### Removed

- Rows are no longer de-duplicated before they are inserted. Duplicates within the supplied batch are inserted as given, and the table is no longer read to skip rows that are already stored, so inserting the same rows again stores them again unless a unique index rejects them. Skipping stored rows read the whole table on every insert and, with `Pure.RelationalSchema.Storage.PostgreSQL.Querying` 0.1.0-preview.0.6.0, failed with `NotSupportedException` because the row-hash projection cannot be translated to SQL. Declare a unique index (`IIndex.IsUnique`) where rows must be unique.
- Removed the dependency on `Pure.RelationalSchema.Storage.HashCodes`.

## [0.1.0-preview.0.4.0] - 2026-10-23

### Changed

- Updated the `Pure.Primitives.String.Operations` dependency from 1.6.0 to 1.7.0. No public API changes.

## [0.1.0-preview.0.3.0] - 2026-10-22

### Changed

- Updated the `Pure.Primitives.String.Operations` dependency from 1.5.1 to 1.6.0. No public API changes.

## [0.1.0-preview.0.2.0] - 2026-10-22

### Changed

- Updated the `Pure.Primitives` dependency from 3.6.5 to 3.7.0. No public API changes.

## [0.1.0-preview.0.1.1] - 2026-10-16

### Security

- Cell values are now escaped before they are written into the `INSERT` statement. Before, a value containing a single quote produced invalid SQL, and a crafted value could run arbitrary SQL, such as `x'); DROP TABLE ...; --`.

## [0.1.0-preview.0.1.0] - 2026-10-15

### Added

- Initial release: row insertion (`PostgreSqlStoredSchemaDataSetWithInsertedRows`) extracted from `Pure.RelationalSchema.Storage.PostgreSQL` 0.1.0-preview.8.1.2; `IPostgreSqlStoredSchemaDataSet` now comes from `Pure.RelationalSchema.Storage.PostgreSQL.Abstractions`.

### Changed

- The package is now marked AOT/trimming compatible (`IsAotCompatible`); the existing-row lookup no longer goes through `Queryable.AsQueryable`.
