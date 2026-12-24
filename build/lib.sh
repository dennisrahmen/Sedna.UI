# What the scripts in build/ share. Sourced, never run:
#
#     source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
#     accept 0 "--check" "$@"
#
# Runs on bash 3.2, because a script asks for a newer one only after it.

# accept <most positional arguments> "<options>" "$@"
#
# Stops the script before it has done anything when it was called with something it does not
# know: a mistyped --check would otherwise write the files it was asked to compare. The options
# are separated by spaces, and one that takes a value ends in "=" (`--out=` for `--out <file>`).
# What comes after `--` is not looked at. -h and --help print the comment at the top of the
# script, which says how it is used.
accept() {
    local most="$1" options=" $2 " script="${BASH_SOURCE[1]}" count=0
    shift 2
    while [ $# -gt 0 ]; do
        case "$1" in
            -h|--help)
                awk 'NR == 1 { next } !/^#/ { exit } { sub(/^# ?/, ""); print }' "$script"
                exit 0 ;;
            --) return 0 ;;
            -*)
                case "$options" in
                    *" $1 "*) shift ;;
                    *" $1= "*)
                        [ $# -gt 1 ] || refuse "$script" "$1 needs a value"
                        shift 2 ;;
                    *) refuse "$script" "unknown option $1" ;;
                esac ;;
            *)
                count=$((count + 1))
                [ "$count" -le "$most" ] || refuse "$script" "unexpected argument $1"
                shift ;;
        esac
    done
}

refuse() {
    echo "$(basename "$1"): $2" >&2
    awk -v name="build/$(basename "$1")" 'NR > 1 && !/^#/ { exit } index($0, name) { sub(/^# ?(Usage: *)?/, ""); sub(/^ +/, ""); print "  " $0 }' "$1" >&2
    exit 2
}
