#!/usr/bin/env python3
"""Choose and check the PostgreSQL tests of the CI job "Test PostgreSQL stores".

    python3 -I tools/ci/postgres_tests.py filter               prints the `dotnet test --filter` expression
    python3 -I tools/ci/postgres_tests.py check <results_dir>  fails unless a PostgreSQL case ran
    python3 -I tools/ci/postgres_tests.py self-test

The filter is read from the test sources, so a new test class on the providers joins the job by itself.
"""

import glob
import os
import re
import sys
import tempfile
import xml.etree.ElementTree as ET
from xml.sax.saxutils import quoteattr

TEST_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "tests", "server", "Carbon.Host.Tests")
USES = re.compile(r"\[OnEachProvider\b|\b(?:TestDatabase|MailFixture)\.(?:Providers|Enabled)\b|\bMailFixture\.CreateAsync\b")
TEST_CLASS = re.compile(r"^(?:public|internal)\s+(?:sealed\s+)?(?:partial\s+)?class\s+(\w+Tests)\b", re.MULTILINE)
POSTGRES_CASE = re.compile(r"\bprovider: Postgres\b")
TRX = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def provider_classes(test_dir):
    classes = set()
    for path in glob.glob(os.path.join(test_dir, "**", "*.cs"), recursive=True):
        with open(path, encoding="utf-8-sig") as source:
            text = source.read()
        if USES.search(text):
            classes.update(TEST_CLASS.findall(text))
    return sorted(classes)


def test_filter(test_dir):
    classes = provider_classes(test_dir)
    if not classes:
        sys.exit("::error::no test class uses the database providers")
    # The dot after the name keeps one class from selecting another that only begins with it.
    return "|".join(f"FullyQualifiedName~Carbon.Host.Tests.{name}." for name in classes)


def postgres_cases(results_dir):
    count = 0
    for path in glob.glob(os.path.join(results_dir, "**", "*.trx"), recursive=True):
        for result in ET.parse(path).getroot().iterfind(".//t:UnitTestResult", TRX):
            if result.get("outcome") != "NotExecuted" and POSTGRES_CASE.search(result.get("testName", "")):
                count += 1
    return count


def self_test():
    with tempfile.TemporaryDirectory() as root:
        def write(name, text):
            with open(os.path.join(root, name), "w", encoding="utf-8") as file:
                file.write(text)

        write("A.cs", "public sealed class MailTests\n{\n    [OnEachProvider]\n}\n")
        write("B.cs", "public sealed class AuctionTests\n{\n    var all = TestDatabase.Enabled;\n}\n")
        write("C.cs", "public sealed class ChestTests\n{\n    TestDatabase.Create(DatabaseProvider.Sqlite);\n}\n")
        write("D.cs", "internal sealed class MailFixture\n{\n    Providers => TestDatabase.Providers;\n}\n")
        assert provider_classes(root) == ["AuctionTests", "MailTests"], provider_classes(root)

        def trx(*results):
            rows = "".join(f'<UnitTestResult testName={quoteattr(n)} outcome="{o}"/>' for n, o in results)
            write("run.trx", f'<TestRun xmlns="{TRX["t"]}"><Results>{rows}</Results></TestRun>')

        trx(("MailTests.A(provider: Sqlite)", "Passed"), ("HostOptions.B(value: \"postgres\")", "Passed"))
        assert postgres_cases(root) == 0
        trx(("MailTests.A(provider: Postgres)", "NotExecuted"))
        assert postgres_cases(root) == 0
        trx(("MailTests.A(provider: Postgres)", "Passed"), ("MailTests.C(provider: Postgres, x: 1)", "Failed"))
        assert postgres_cases(root) == 2
    assert provider_classes(TEST_DIR), "the real test sources must have provider classes"
    print("postgres_tests: self-test OK")


def main(argv):
    if argv == ["filter"]:
        print(test_filter(TEST_DIR))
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
