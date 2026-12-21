"""Checks that the files of a market data store read correctly from Python (docs/05-format-market-data.md §3, §4, §7).

Usage: python check_store.py <folder>, the folder of a store, such as the one `Njord.Benchmarks massive --store` fills.
Needs pyarrow. Exits with 1 when a file breaks the schema, version 1, or does not match its name.
"""

import datetime
import os
import re
import sys

import pyarrow as pa
import pyarrow.compute as pc
import pyarrow.parquet as pq

TIMESTAMP = pa.timestamp("ns", tz="UTC")
PRICE = pa.decimal128(18, 9)
QUANTITY = pa.decimal128(18, 6)
NANOSECONDS_PER_DAY = 86_400 * 1_000_000_000

TICK_TIMES = [("instrument_id", pa.int32(), False), ("exchange_time", TIMESTAMP, False), ("receive_time", TIMESTAMP, False)]
SCHEMAS = {
    "trades": TICK_TIMES + [("price", PRICE, False), ("size", QUANTITY, False)],
    "quotes": TICK_TIMES + [("bid", PRICE, True), ("bid_size", QUANTITY, False), ("ask", PRICE, True), ("ask_size", QUANTITY, False)],
    "bars": [
        ("instrument_id", pa.int32(), False),
        ("start", TIMESTAMP, False),
        ("open", PRICE, False),
        ("high", PRICE, False),
        ("low", PRICE, False),
        ("close", PRICE, False),
        ("volume", QUANTITY, False),
    ],
}
FILE_NAME = re.compile(r"^(\d{4}-\d{2}-\d{2})\.v(\d{8}T\d{15}Z)\.(complete|incomplete)\.(\d+)\.parquet$")


def check_file(path, data_type):
    match = FILE_NAME.match(os.path.basename(path))
    if not match:
        return ["name does not follow §7.2"]
    day, _, completeness, count = match.groups()
    table = pq.read_table(path)
    keys = {key.decode(): value.decode() for key, value in (pq.ParquetFile(path).metadata.metadata or {}).items()}
    problems = []
    for name, expected_type, nullable in SCHEMAS["bars" if data_type.startswith("bars-") else data_type]:
        if name not in table.schema.names:
            problems.append(f"column {name} is missing")
            continue
        field = table.schema.field(name)
        if field.type != expected_type or field.nullable != nullable:
            problems.append(f"column {name} is {field.type} nullable={field.nullable}, expected {expected_type} nullable={nullable}")
    expected_keys = {
        "njord.schema_version": "1",
        "njord.data_type": data_type,
        "njord.day": day,
        "njord.complete": "true" if completeness == "complete" else "false",
    }
    for key, value in expected_keys.items():
        if keys.get(key) != value:
            problems.append(f"{key} is {keys.get(key)}, expected {value}")
    for key in ["njord.series", "njord.source", "njord.provenance.dataset", "njord.provenance.retrieved_at", "njord.provenance.connector_version"]:
        if not keys.get(key):
            problems.append(f"{key} is missing")
    if table.num_rows != int(count):
        problems.append(f"{table.num_rows} rows, the name says {count}")
    if table.num_rows > 0 and not problems:
        time_column = "start" if data_type.startswith("bars-") else "exchange_time"
        times = table.column(time_column).cast(pa.int64())
        day_start = int(datetime.datetime.fromisoformat(day).replace(tzinfo=datetime.timezone.utc).timestamp()) * 1_000_000_000
        if pc.min(times).as_py() < day_start or pc.max(times).as_py() >= day_start + NANOSECONDS_PER_DAY:
            problems.append(f"{time_column} outside {day}")
        values = times.to_pylist()
        if any(later < earlier for earlier, later in zip(values, values[1:])):
            problems.append(f"{time_column} out of order")
    return problems


def main(folder):
    root = os.path.join(folder, "marketdata")
    failures = 0
    checked = 0
    for directory, _, names in sorted(os.walk(root)):
        for name in sorted(names):
            if not name.endswith(".parquet"):
                continue
            data_type = os.path.relpath(directory, root).replace("\\", "/").split("/")[0]
            problems = check_file(os.path.join(directory, name), data_type)
            checked += 1
            print(f"{data_type}/{name}: {'ok' if not problems else 'FAILED'}")
            for problem in problems:
                print(f"  - {problem}")
            failures += 1 if problems else 0
    if checked == 0:
        print("No file found.")
        return 1
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
