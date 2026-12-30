class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.5"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.5/opener-darwin-arm64.tar.gz"
      sha256 "2f0a9b1d422a53ee06b6e2d24e40cfb586cb306cc108118023871f7cc48e4c4c"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.5/opener-darwin-x64.tar.gz"
      sha256 "aaf005dbd4b9cb9cf64f3981fbf609d99cb2929a06ffb84f11338cd1f26bdbe0"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.5/opener-linux-arm64.tar.gz"
      sha256 "86b6479d1157bfb28bc95e98dd8dda76724f1f4f7c2db5d1271cd784a5a070ad"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.5/opener-linux-x64.tar.gz"
      sha256 "017f954c56537e9f68061a7482cd90a6cbd00a3dd8c29964d0316278749a7ce4"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
