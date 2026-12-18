#!/usr/bin/env bash
# Build and package eWatson.Passkeys NuGet packages

set -e

# Default values
CONFIGURATION="Release"
VERSION=""
CLEAN=true
SKIP_BUILD=false
INCLUDE_SYMBOLS=true
OUTPUT_DIR="./nupkgs"

# Colors
CYAN='\033[0;36m'
GREEN='\033[0;32m'
RED='\033[0;31m'
GRAY='\033[0;90m'
NC='\033[0m' # No Color

# Helper functions
write_step() {
    echo -e "\n${CYAN}==> $1${NC}"
}

write_success() {
    echo -e "${GREEN}✓ $1${NC}"
}

write_error() {
    echo -e "${RED}✗ $1${NC}"
}

# Usage information
usage() {
    cat << EOF
Usage: $0 [OPTIONS]

Build and package eWatson.Passkeys NuGet packages. Runs the tests of the browser script
(Node.js needed) and the .NET tests first.

OPTIONS:
    -v, --version VERSION       Override package version
    -c, --configuration CONFIG  Build configuration (Debug|Release, default: Release)
    --no-clean                  Skip cleaning previous packages
    --skip-build                Skip explicit solution build and run pack directly
    --no-symbols                Do not create a .snupkg symbol package
    -h, --help                  Show this help message

EXAMPLES:
    $0
        Build and pack all projects with Release configuration

    $0 -v 1.0.0-preview.2
        Build and pack with a specific version

    $0 -c Debug
        Build and pack with Debug configuration

    $0 --skip-build
        Skip the explicit solution build and run pack directly
EOF
    exit 0
}

# Parse arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        -v|--version)
            VERSION="$2"
            shift 2
            ;;
        -c|--configuration)
            CONFIGURATION="$2"
            shift 2
            ;;
        --no-clean)
            CLEAN=false
            shift
            ;;
        --skip-build)
            SKIP_BUILD=true
            shift
            ;;
        --no-symbols)
            INCLUDE_SYMBOLS=false
            shift
            ;;
        -h|--help)
            usage
            ;;
        *)
            echo "Unknown option: $1"
            usage
            ;;
    esac
done

# Ensure output directory exists
if [ ! -d "$OUTPUT_DIR" ]; then
    mkdir -p "$OUTPUT_DIR"
    write_success "Created output directory: $OUTPUT_DIR"
fi

# Clean previous packages
if [ "$CLEAN" = true ]; then
    write_step "Cleaning previous packages"
    rm -f "$OUTPUT_DIR"/*.nupkg
    rm -f "$OUTPUT_DIR"/*.snupkg
    write_success "Cleaned output directory"
fi

# Browser script tests: Node's own runner, no npm package. Node is needed to pack.
write_step "Testing the browser script"
if ! command -v node > /dev/null 2>&1; then
    write_error "Node.js not found: it runs the tests of the browser script (node --test)"
    exit 1
fi
if ! node --test tests/eWatson.Passkeys.Scripts.Tests; then
    write_error "Browser script tests failed"
    exit 1
fi
write_success "Browser script tests passed"

# Build solution
if [ "$SKIP_BUILD" = false ]; then
    write_step "Restoring NuGet packages"
    dotnet restore eWatson.Passkeys.slnx
    write_success "Restore completed"

    write_step "Building solution ($CONFIGURATION)"
    BUILD_ARGS=(build eWatson.Passkeys.slnx --configuration "$CONFIGURATION")

    if [ -n "$VERSION" ]; then
        BUILD_ARGS+=("-p:Version=$VERSION")
    fi

    dotnet "${BUILD_ARGS[@]}"
    write_success "Build completed"
fi

# .NET tests of the whole solution: no package from a build whose tests fail. After the build
# above, the tests run on its output; with --skip-build, dotnet test builds them itself.
write_step "Running the .NET tests ($CONFIGURATION)"
TEST_ARGS=(test eWatson.Passkeys.slnx --configuration "$CONFIGURATION")

if [ "$SKIP_BUILD" = true ]; then
    if [ -n "$VERSION" ]; then
        TEST_ARGS+=("-p:Version=$VERSION")
    fi
else
    TEST_ARGS+=(--no-build)
fi

if ! dotnet "${TEST_ARGS[@]}"; then
    write_error ".NET tests failed"
    exit 1
fi
write_success ".NET tests passed"

# Pack the projects under src/ only: packing the solution warns about every project that is
# not packable (the sample).
write_step "Creating NuGet packages"

PACK_ARGS=(
    --configuration "$CONFIGURATION"
    --output "$OUTPUT_DIR"
)

if [ "$SKIP_BUILD" = true ]; then
    PACK_ARGS+=(--no-restore)
fi

if [ "$INCLUDE_SYMBOLS" = true ]; then
    PACK_ARGS+=(--include-symbols -p:SymbolPackageFormat=snupkg)
fi

if [ -n "$VERSION" ]; then
    PACK_ARGS+=("-p:Version=$VERSION")
fi

for project in src/*/*.csproj; do
    dotnet pack "$project" "${PACK_ARGS[@]}"
done

write_success "Packages created successfully"

# Display created packages
write_step "Created packages"
for package in "$OUTPUT_DIR"/*.nupkg; do
    if [[ ! "$package" == *.symbols.nupkg ]]; then
        filename=$(basename "$package")
        size=$(du -h "$package" | cut -f1)
        echo -e "  ${GRAY}• $filename ($size)${NC}"
    fi
done

echo ""
write_success "Packaging complete! Output: $OUTPUT_DIR"
echo ""
