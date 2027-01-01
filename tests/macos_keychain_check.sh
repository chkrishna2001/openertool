#!/bin/bash
# Proves that `o` really uses the macOS Keychain. A failed Keychain write falls back to an
# encrypted file without a word, so every other test passes either way.
#
# Usage: bash tests/macos_keychain_check.sh [path to o]
# All secrets here are dummy values. Do not add `set -x`.
set -eo pipefail

O="${1:-o}"
PASSWORD='dummy pass "quoted" and back\slash \" end\'
TOKEN='ghp_dummy_token_not_real_0000'
VALUE='dummy text value'

fail() { echo "::error::Keychain check: $1"; exit 1; }
step() { echo "--- $1"; }

[ "$(uname -s)" = "Darwin" ] || fail "this check only runs on macOS"

# `pwd` removes the double slash that TMPDIR leaves, so the path matches what .NET hashes.
SANDBOX="$(cd "$(mktemp -d -t opener-keychain)" && pwd)"
KEYCHAIN="$SANDBOX/check.keychain-db"
ORIGINAL_DEFAULT="$(security default-keychain -d user | sed -e 's/^[[:space:]]*"//' -e 's/"$//')"
ORIGINAL_LIST=()
while IFS= read -r line; do
	ORIGINAL_LIST+=("$line")
done < <(security list-keychains -d user | sed -e 's/^[[:space:]]*"//' -e 's/"$//')

cleanup() {
	security list-keychains -d user -s "${ORIGINAL_LIST[@]}" || true
	security default-keychain -d user -s "$ORIGINAL_DEFAULT" || true
	security delete-keychain "$KEYCHAIN" 2>/dev/null || true
	rm -rf "$SANDBOX"
}
trap cleanup EXIT

step "Temporary keychain, unlocked, no auto-lock, used as the default"
security create-keychain -p dummy-keychain-password "$KEYCHAIN"
security set-keychain-settings "$KEYCHAIN"
security unlock-keychain -p dummy-keychain-password "$KEYCHAIN"
security list-keychains -d user -s "$KEYCHAIN" "${ORIGINAL_LIST[@]}"
security default-keychain -d user -s "$KEYCHAIN"

use_home() {
	export OPENER_HOME="$SANDBOX/$1/home"
	export OPENER_DATA_DIR="$SANDBOX/$1/data"
	mkdir -p "$OPENER_HOME" "$OPENER_DATA_DIR"
	PASSWORD_FILE="$OPENER_HOME/.opener/.internal_pass"
	TOKEN_FILE="$OPENER_HOME/.opener/.internal_pass_git-sync"
	# The keychain item names carry a hash of OPENER_HOME (CredentialServiceFactory.ScopeFor).
	local scope
	scope="_$(printf '%s' "$OPENER_HOME" | shasum -a 256 | cut -c1-12 | tr 'a-f' 'A-F')"
	PASSWORD_ITEM="opener$scope"
	TOKEN_ITEM="opener-git-sync$scope"
}

# Without -w, `security` prints attributes only, never the secret.
find_item() {
	security find-generic-password -a "$(id -un)" -s "$1" "$KEYCHAIN" >/dev/null 2>&1
}

expect_item_holds() {
	find_item "$1" || fail "no keychain item '$1'"
	local stored
	stored="$(security find-generic-password -a "$(id -un)" -s "$1" -w "$KEYCHAIN")"
	[ "$stored" = "$2" ] || fail "keychain item '$1' does not hold the value that was set"
}

expect_item_gone() {
	local code=0
	find_item "$1" || code=$?
	# 44 is errSecItemNotFound; anything else is not proof that the item is gone.
	[ "$code" -eq 44 ] || fail "keychain item '$1' is not gone (security exit code $code)"
}

# First show that the file checks below can fail: with a `security` that always errors,
# both writes must land in exactly the files that the real run requires to be absent.
step "Control: a broken 'security' leaves the fallback files"
mkdir -p "$SANDBOX/broken"
printf '#!/bin/sh\nexit 1\n' > "$SANDBOX/broken/security"
chmod +x "$SANDBOX/broken/security"
use_home control
PATH="$SANDBOX/broken:$PATH" "$O" config set-encryption portable --password "$PASSWORD" -y </dev/null
[ -f "$PASSWORD_FILE" ] || fail "control: no password fallback file, so its absence would prove nothing"
PATH="$SANDBOX/broken:$PATH" "$O" config set-sync-token "$TOKEN" </dev/null
[ -f "$TOKEN_FILE" ] || fail "control: no token fallback file, so its absence would prove nothing"

use_home real

step "set-encryption portable stores the password in the keychain"
"$O" config set-encryption portable --password "$PASSWORD" -y </dev/null
[ ! -e "$PASSWORD_FILE" ] || fail "the password went to the fallback file: the keychain write failed"
expect_item_holds "$PASSWORD_ITEM" "$PASSWORD"

step "add and read back, with the password coming from the keychain"
"$O" add kc-text "$VALUE" -t Text </dev/null >/dev/null
# stdin is not a terminal, so `o` cannot ask for the password.
read_back="$("$O" kc-text -r </dev/null)"
[ "$read_back" = "$VALUE" ] || fail "the key did not read back"
[ ! -e "$PASSWORD_FILE" ] || fail "a password fallback file appeared"

step "set-sync-token stores the token in the keychain"
"$O" config set-sync-token "$TOKEN" </dev/null
[ ! -e "$TOKEN_FILE" ] || fail "the token went to the fallback file: the keychain write failed"
expect_item_holds "$TOKEN_ITEM" "$TOKEN"

step "clear-sync-token removes the token item only"
"$O" config clear-sync-token </dev/null
expect_item_gone "$TOKEN_ITEM"
expect_item_holds "$PASSWORD_ITEM" "$PASSWORD"

step "clear-password removes the password item"
"$O" config clear-password </dev/null
expect_item_gone "$PASSWORD_ITEM"
if "$O" kc-text -r </dev/null >/dev/null 2>&1; then
	fail "the vault still opens after clear-password"
fi

echo "Keychain check passed."
