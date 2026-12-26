# shellcheck shell=bash
# Sourced by capture.sh: what a failed scenario (with KEEP_LOGS=1 every scenario) leaves beside where its picture would be.
# Reads WORK and OUT_DIR. The accounts and the database stay in WORK: they are never kept.

evidence_discard() { # $1 = scenario name
    rm -f "$OUT_DIR/$1".{server.log,client.log,companion.log,crashreport.json,dmp}
}

# The logs, the runtime's crash report if the server wrote one, and its dump only with KEEP_DUMP=1.
evidence_keep() { # $1 = scenario name
    local file
    for file in "$1.server.log" "$1.client.log" "$1.companion.log"; do
        if [[ -f "$WORK/$file" ]]; then
            cp "$WORK/$file" "$OUT_DIR/$file"
        fi
    done
    if [[ -f "$WORK/$1.dmp.crashreport.json" ]]; then
        cp "$WORK/$1.dmp.crashreport.json" "$OUT_DIR/$1.crashreport.json"
    fi
    if [[ "${KEEP_DUMP:-0}" == "1" && -f "$WORK/$1.dmp" ]]; then
        cp "$WORK/$1.dmp" "$OUT_DIR/$1.dmp"
    fi
}
