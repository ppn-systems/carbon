# shellcheck shell=bash
# Sourced by capture.sh and filmstrip.sh: the loader path the screenshot tool's client needs.
#
# The client's GLFW comes from the Ultz.Native.GLFW NuGet package. Silk.NET does not look in the runtimes/ folder the
# build puts it in, so that folder has to be on the loader path; no system libglfw3 is needed.

client_library_path() { # $1 = the built Carbon.ScreenshotTool.dll
    local rid
    case "$(uname -m)" in
        aarch64|arm64) rid=linux-arm64 ;;
        armv7l) rid=linux-arm ;;
        *) rid=linux-x64 ;;
    esac
    echo "$(dirname "$1")/runtimes/$rid/native${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
}
