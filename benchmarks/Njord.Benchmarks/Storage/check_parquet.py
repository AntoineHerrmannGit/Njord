"""Checks that the day files written by the Parquet measure read correctly from Python (docs/05-format-market-data.md).

Usage: python check_parquet.py <folder>, the folder given to `Njord.Benchmarks parquet --keep <folder>`.
Needs pyarrow. Exits with 1 when a file breaks the schema, version 1.
"""

import json
import os
import sys
from decimal import Decimal

import pyarrow as pa
import pyarrow.parquet as pq

TIMESTAMP = pa.timestamp("ns", tz="UTC")
PRICE = pa.decimal128(18, 9)
QUANTITY = pa.decimal128(18, 6)

EXPECTED_SCHEMAS = {
    "trades": [
        ("instrument_id", pa.int32(), False),
        ("exchange_time", TIMESTAMP, False),
        ("receive_time", TIMESTAMP, False),
        ("price", PRICE, False),
        ("size", QUANTITY, False),
    ],
    "quotes": [
        ("instrument_id", pa.int32(), False),
        ("exchange_time", TIMESTAMP, False),
        ("receive_time", TIMESTAMP, False),
        ("bid", PRICE, True),
        ("bid_size", QUANTITY, False),
        ("ask", PRICE, True),
        ("ask_size", QUANTITY, False),
    ],
}


def check_schema(table, data_type):
    problems = []
    for name, expected_type, nullable in EXPECTED_SCHEMAS[data_type]:
        if name not in table.schema.names:
            problems.append(f"column {name} is missing")
            continue
        field = table.schema.field(name)
        if field.type != expected_type:
            problems.append(f"column {name} is {field.type}, expected {expected_type}")
        if field.nullable != nullable:
            problems.append(f"column {name} nullable is {field.nullable}, expected {nullable}")
    return problems


def check_metadata(path, data_type):
    metadata = pq.ParquetFile(path).metadata.metadata or {}
    keys = {key.decode(): value.decode() for key, value in metadata.items()}
    problems = []
    if keys.get("njord.schema_version") != "1":
        problems.append("njord.schema_version is not 1")
    if keys.get("njord.data_type") != data_type:
        problems.append(f"njord.data_type is {keys.get('njord.data_type')}, expected {data_type}")
    return problems


def check_trades(table, expected):
    problems = []
    times = table.column("exchange_time").cast(pa.int64()).to_pylist()
    prices = table.column("price").to_pylist()
    sizes = table.column("size").to_pylist()
    for row, (time, price, size) in enumerate(expected["trades"]):
        if times[row] != int(time):
            problems.append(f"trade {row}: time {times[row]}, expected {time} (nanoseconds lost)")
        if prices[row] != Decimal(price):
            problems.append(f"trade {row}: price {prices[row]}, expected {price}")
        if sizes[row] != Decimal(size):
            problems.append(f"trade {row}: size {sizes[row]}, expected {size}")
    return problems


def check_quotes(table, expected):
    row = expected["first_empty_ask_row"]
    if row < 0:
        return []
    asks = table.column("ask").to_pylist()
    if asks[row] is not None:
        return [f"quote {row}: empty ask read as {asks[row]}, expected null"]
    return []


def main(folder):
    with open(os.path.join(folder, "expected.json"), encoding="utf-8") as file:
        expected = json.load(file)
    failures = 0
    for name in sorted(os.listdir(folder)):
        if not name.endswith(".parquet"):
            continue
        data_type = "trades" if name.endswith("-trades.parquet") else "quotes"
        path = os.path.join(folder, name)
        table = pq.read_table(path)
        problems = check_schema(table, data_type) + check_metadata(path, data_type)
        problems += check_trades(table, expected) if data_type == "trades" else check_quotes(table, expected)
        status = "ok" if not problems else "FAILED"
        print(f"{name}: {table.num_rows} rows, {status}")
        for problem in problems:
            print(f"  - {problem}")
        failures += 1 if problems else 0
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))
