# shellcheck shell=bash
# Sourced by capture.sh: the kinds of companion, a second client that a scenario logs into the same world.
#
# A row is "the scenario's variable that asks for the kind, with =value when only that value does | the companion's own
# variables". There {} is the value of that
# word, {NAME} the value of another variable of the scenario (without it the variable is left out) and {NAME:-x} the same
# with x instead. CARBON_COMPANION* words are read here and never reach the captured client.
COMPANION_KINDS=(
    'CARBON_COMPANION_TRADE | CARBON_PLAYER_TRADE={}'
    'CARBON_COMPANION_MAIL  | CARBON_MAIL={}'
    'CARBON_COMPANION_DUEL  | CARBON_DUEL={}'
    'CARBON_COMPANION_JOURNEY | CARBON_CAPTURE_JOURNEY={} CARBON_AUTO_WALK=0,0'
    'CARBON_COMPANION_ACT   | CARBON_CAPTURE_ACT={} CARBON_AUTO_WALK=0,0'
    'CARBON_COMPANION_PARTY | CARBON_PARTY={} CARBON_RIFT={CARBON_COMPANION_RIFT}'
    'CARBON_COMPANION_FISHING | CARBON_CAPTURE_FISHING={},again CARBON_AUTO_WALK=0,0'
    'CARBON_COMPANION_FLY   | CARBON_CAPTURE_FLY={} CARBON_AUTO_WALK={CARBON_COMPANION_WALK:-0,0}'
    'CARBON_COMPANION_VOYAGE | CARBON_CAPTURE_VOYAGE={} CARBON_AUTO_ATTACK=1000 CARBON_EQUIP_ARMOR={CARBON_EQUIP_ARMOR} CARBON_UI_PREVIEW=title:{CARBON_COMPANION_TITLE}'
    'CARBON_COMPANION_REST  | CARBON_AUTO_REST={} CARBON_AUTO_WALK=0,0'
    'CARBON_COMPANION=1     | CARBON_AUTO_WALK={CARBON_COMPANION_WALK:-1,0} CARBON_EQUIP_ARMOR={CARBON_EQUIP_ARMOR} CARBON_UI_PREVIEW=title:{CARBON_COMPANION_TITLE}'
)

# How long the companion is logged in before the captured client: the shell's word, unless a scenario says its own with
# CARBON_COMPANION_HEAD_START.
COMPANION_HEAD_START_DEFAULT="${COMPANION_HEAD_START:-6}"

# Sets PLAYER_ENV to the captured client's words and COMPANION_WORDS to the companion's, empty without a companion.
companion_split() { # $1 = the scenario's client env words
    local -a words template
    local -A given=()
    local word row key name value
    PLAYER_ENV=""
    COMPANION_WORDS=""
    read -ra words <<<"$1"
    for word in "${words[@]}"; do
        given["${word%%=*}"]="${word#*=}"
        [[ "$word" == CARBON_COMPANION* ]] || PLAYER_ENV+="$word "
    done

    COMPANION_HEAD_START="${given[CARBON_COMPANION_HEAD_START]:-$COMPANION_HEAD_START_DEFAULT}"

    for row in "${COMPANION_KINDS[@]}"; do
        read -r key <<<"${row%%|*}"
        name="${key%%=*}"
        [[ -v "given[$name]" && ("$key" == "$name" || "$key" == "$name=${given[$name]}") ]] || continue
        read -ra template <<<"${row#*|}"
        for word in "${template[@]}"; do
            word="${word//\{\}/${given[$name]}}"
            if [[ "$word" =~ \{([A-Z_]+)(:-([^\}]*))?\} ]]; then
                if [[ -v "given[${BASH_REMATCH[1]}]" ]]; then
                    value="${given[${BASH_REMATCH[1]}]}"
                elif [[ -n "${BASH_REMATCH[2]}" ]]; then
                    value="${BASH_REMATCH[3]}"
                else
                    continue
                fi
                word="${word/"${BASH_REMATCH[0]}"/$value}"
            fi
            COMPANION_WORDS+="$word "
        done
        return 0
    done
}
