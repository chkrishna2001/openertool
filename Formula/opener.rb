class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.9.0"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.9.0/opener-darwin-arm64.tar.gz"
      sha256 "4bd0f0c301e7a602d86ca3742ce8b6cc906e5ef00f1bf3398eef431c7578879d"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.9.0/opener-darwin-x64.tar.gz"
      sha256 "e74560d5c2559309a1c1d18ac755689707464aff903e2821130c7b4c3fd5af2b"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.9.0/opener-linux-arm64.tar.gz"
      sha256 "00c0a1a8510d1cca793a4ed77fa5b953dbaa9b852b7a756c587965ef313f0dfd"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.9.0/opener-linux-x64.tar.gz"
      sha256 "c3fe7c74028ea7f0ead578736c8bcc0dea9f49f2200fb3f9cb8f85c358d98ffe"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
