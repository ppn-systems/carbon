#!/usr/bin/env python3
"""Choose and check the PostgreSQL tests of the CI job "Test PostgreSQL stores".

    python3 -I tools/ci/postgres_tests.py filter               prints the `dotnet test --filter` expression
    python3 -I tools/ci/postgres_tests.py check <results_dir>  fails unless a PostgreSQL case ran
    python3 -I tools/ci/postgres_tests.py self-test

The filter selects every case that takes PostgreSQL as its argument named `provider`, so a new test on the providers
joins the job by itself. Their SQLite cases run in the server shards.
"""

import glob
import os
import re
import sys
import tempfile
import xml.etree.ElementTree as ET
from xml.sax.saxutils import quoteattr

FILTER = "DisplayName~provider: Postgres"
POSTGRES_CASE = re.compile(r"\bprovider: Postgres\b")
TRX = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def postgres_cases(results_dir):
    count = 0
    for path in glob.glob(os.path.join(results_dir, "**", "*.trx"), recursive=True):
        for result in ET.parse(path).getroot().iterfind(".//t:UnitTestResult", TRX):
            if result.get("outcome") != "NotExecuted" and POSTGRES_CASE.search(result.get("testName", "")):
                count += 1
    return count


def self_test():
    with tempfile.TemporaryDirectory() as root:
        def trx(*results):
            rows = "".join(f'<UnitTestResult testName={quoteattr(n)} outcome="{o}"/>' for n, o in results)
            with open(os.path.join(root, "run.trx"), "w", encoding="utf-8") as file:
                file.write(f'<TestRun xmlns="{TRX["t"]}"><Results>{rows}</Results></TestRun>')

        trx(("MailTests.A(provider: Sqlite)", "Passed"), ("HostOptions.B(value: \"postgres\")", "Passed"))
        assert postgres_cases(root) == 0
        trx(("MailTests.A(provider: Postgres)", "NotExecuted"))
        assert postgres_cases(root) == 0
        trx(("MailTests.A(provider: Postgres)", "Passed"), ("MailTests.C(provider: Postgres, x: 1)", "Failed"))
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
