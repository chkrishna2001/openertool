#!/bin/bash
set -e

# Repository configuration
REPO="chkrishna2001/openertool"
BINARY_NAME="o"

# Detect OS
OS="$(uname -s | tr '[:upper:]' '[:lower:]')"
case "$OS" in
  darwin)
    OS_NAME="darwin"
    ;;
  linux)
    OS_NAME="linux"
    ;;
  *)
    echo "Unsupported OS: $OS"
    exit 1
    ;;
esac

# Detect Architecture
ARCH="$(uname -m)"
case "$ARCH" in
  x86_64|amd64)
    ARCH_NAME="x64"
    ;;
  arm64|aarch64)
    ARCH_NAME="arm64"
    ;;
  *)
    echo "Unsupported architecture: $ARCH"
    exit 1
    ;;
esac

RELEASE_ASSET_NAME="opener-${OS_NAME}-${ARCH_NAME}.tar.gz"

# The /releases/latest/download/ address needs no GitHub API call, which is rate-limited per IP.
RELEASE_URL="https://github.com/${REPO}/releases/latest/download"
DOWNLOAD_URL="${RELEASE_URL}/${RELEASE_ASSET_NAME}"

# Determine installation directory
INSTALL_DIR="/usr/local/bin"
if [ ! -w "$INSTALL_DIR" ]; then
  INSTALL_DIR="$HOME/.local/bin"
  mkdir -p "$INSTALL_DIR"
  PATH_WARNING=1
else
  PATH_WARNING=0
fi

# Create a temporary directory for extraction
TEMP_DIR=$(mktemp -d)
clean_up() {
  rm -rf "$TEMP_DIR"
}
trap clean_up EXIT

echo "Downloading $DOWNLOAD_URL..."
curl -fsSL "$DOWNLOAD_URL" -o "${TEMP_DIR}/${RELEASE_ASSET_NAME}"

echo "Verifying checksum..."
curl -fsSL "${RELEASE_URL}/SHA256SUMS" -o "${TEMP_DIR}/SHA256SUMS"
EXPECTED=$(awk -v name="$RELEASE_ASSET_NAME" '{ sub(/\r$/, "") } $2 == name { print $1 }' "${TEMP_DIR}/SHA256SUMS")
if command -v sha256sum >/dev/null 2>&1; then
  ACTUAL=$(sha256sum "${TEMP_DIR}/${RELEASE_ASSET_NAME}" | awk '{ print $1 }')
elif command -v shasum >/dev/null 2>&1; then
  ACTUAL=$(shasum -a 256 "${TEMP_DIR}/${RELEASE_ASSET_NAME}" | awk '{ print $1 }')
else
  echo "Error: sha256sum or shasum is needed to verify the download."
  exit 1
fi

if [ -z "$EXPECTED" ] || [ "$EXPECTED" != "$ACTUAL" ]; then
  echo "Error: checksum mismatch for ${RELEASE_ASSET_NAME}. Nothing was installed."
  exit 1
fi

echo "Extracting binary..."
tar -xzf "${TEMP_DIR}/${RELEASE_ASSET_NAME}" -C "$TEMP_DIR"

if [ ! -f "${TEMP_DIR}/${BINARY_NAME}" ]; then
  echo "Error: Binary '${BINARY_NAME}' was not found in the downloaded archive."
  exit 1
fi

echo "Installing to ${INSTALL_DIR}/${BINARY_NAME}..."
mv "${TEMP_DIR}/${BINARY_NAME}" "${INSTALL_DIR}/${BINARY_NAME}"
chmod +x "${INSTALL_DIR}/${BINARY_NAME}"

echo "Opener has been successfully installed!"
echo "You can now run: o --help"

if [ "$PATH_WARNING" -eq 1 ]; then
  case :$PATH: in
    *:$INSTALL_DIR:*) ;;
    *)
      echo ""
      echo "WARNING: ${INSTALL_DIR} is not in your PATH."
      echo "To run 'o' from anywhere, please add the following line to your shell profile (~/.bashrc, ~/.zshrc, or ~/.bash_profile):"
      echo "  export PATH=\"\$PATH:${INSTALL_DIR}\""
      ;;
  esac
fi
