class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.2"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.2/opener-darwin-arm64.tar.gz"
      sha256 "0cdcab76973551a61b35bfcbf436d2ccf2574a41f501238afab3c8cacd32c433"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.2/opener-darwin-x64.tar.gz"
      sha256 "2a5d1d0aea95516c89842e763a07f4e1c583d63dc2cdb4d817882e3b1cbc60e3"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.2/opener-linux-arm64.tar.gz"
      sha256 "6b1492d18a23164a67200610ac4af8fa2f23a57572756a6b4a48c84e2207ab54"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.2/opener-linux-x64.tar.gz"
      sha256 "1c424f66f0b3fe3480c58160eb6b0ed6cd3456b0abba1e1a34e86bd390491159"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
