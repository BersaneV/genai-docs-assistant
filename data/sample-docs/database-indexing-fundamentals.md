# Database Indexing Fundamentals

An index is an additional data structure that lets the database find rows without scanning the whole table. Most relational databases implement indexes as B-trees, which keep keys sorted and allow lookups, range scans and ordered reads in logarithmic time.

## When an index helps

Indexes speed up queries that filter, join or sort on the indexed columns. A column with high selectivity, where each value matches few rows, benefits the most. A column with only a few distinct values, such as a boolean flag, rarely benefits from an index on its own because the database still has to read a large share of the table.

## Composite indexes

A composite index covers several columns, and the order of the columns matters. The index can serve queries that filter on its leftmost columns, so an index on country and city helps a filter on country, or on country and city, but not a filter on city alone. Put equality conditions first and range conditions last.

## The cost of indexes

Every index must be updated on each insert, update and delete, so too many indexes slow down writes and consume storage. Indexes that no query uses should be removed. Measure with the query plan, using an explain statement, rather than guessing which queries use which indexes.

## Common pitfalls

Applying a function to an indexed column in the filter, such as lower-casing a name, usually prevents the index from being used unless a matching expression index exists. A leading wildcard in a text pattern has the same effect. Implicit type conversions between a number column and a text parameter can also turn an index lookup into a full table scan.
