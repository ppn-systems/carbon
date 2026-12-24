#!/usr/bin/env python3
"""Choose and check the PostgreSQL tests of the CI job "Test PostgreSQL stores".

    python3 -I tools/ci/postgres_tests.py filter               prints the `dotnet test --filter` expression
    python3 -I tools/ci/postgres_tests.py check <results_dir>  fails unless a PostgreSQL case ran
    python3 -I tools/ci/postgres_tests.py self-test

The filter selects every case that takes PostgreSQL as its argument named `provider`, so a new test on the providers
joins the job by itself. Their SQLite cases run in the server shards.
"""

import os
import re
import sys
import tempfile
import xml.etree.ElementTree as ET
from xml.sax.saxutils import quoteattr

# -I leaves the script's folder off the path.
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import trx  # noqa: E402

FILTER = "DisplayName~provider: Postgres"
POSTGRES_CASE = re.compile(r"\bprovider: Postgres\b")


def postgres_cases(results_dir):
    return sum(1 for path in trx.files(results_dir) for name, outcome in trx.rows(ET.parse(path).getroot())
               if outcome != "NotExecuted" and POSTGRES_CASE.search(name))


def self_test():
    with tempfile.TemporaryDirectory() as root:
        def write(*results):
            rows = "".join(f'<UnitTestResult testName={quoteattr(n)} outcome="{o}"/>' for n, o in results)
            with open(os.path.join(root, "run.trx"), "w", encoding="utf-8") as file:
                file.write(f'<TestRun xmlns="{trx.TRX["t"]}"><Results>{rows}</Results></TestRun>')

        write(("MailTests.A(provider: Sqlite)", "Passed"), ("HostOptions.B(value: \"postgres\")", "Passed"))
        assert postgres_cases(root) == 0
        write(("MailTests.A(provider: Postgres)", "NotExecuted"))
        assert postgres_cases(root) == 0
        write(("MailTests.A(provider: Postgres)", "Passed"), ("MailTests.C(provider: Postgres, x: 1)", "Failed"))
        assert postgres_cases(root) == 2
    # The filter and the count name the same cases.
    assert POSTGRES_CASE.search(FILTER.split("~", 1)[1])
    print("postgres_tests: self-test OK")


def main(argv):
    if argv == ["filter"]:
        print(FILTER)
    elif len(argv) == 2 and argv[0] == "check":
        count = postgres_cases(argv[1])
        print(f"PostgreSQL cases run: {count}")
        if count == 0:
            sys.exit("::error::no PostgreSQL case ran")
    elif argv == ["self-test"]:
        self_test()
    else:
        sys.exit(__doc__)


main(sys.argv[1:])
