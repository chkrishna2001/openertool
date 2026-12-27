class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.1"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.1/opener-darwin-arm64.tar.gz"
      sha256 "8f2cad711ae33f6109b80673c118808789821a7db26e14fd0c419341f0d12bda"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.1/opener-darwin-x64.tar.gz"
      sha256 "ab0781c96d102fb38957f4a132d6b3fcf7f245738b2346eec5d9e958d6a0dde5"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.1/opener-linux-arm64.tar.gz"
      sha256 "1e2114b697ccc5a4c43ab539dd27eacf99f009712fe128c14d51f4633f7dad88"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.1/opener-linux-x64.tar.gz"
      sha256 "9e43003774e66a9f314a27dbc0cf63cd695bf0d5ea356525ef7c67d877730636"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
