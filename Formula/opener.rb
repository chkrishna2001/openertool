class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.10.0"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.10.0/opener-darwin-arm64.tar.gz"
      sha256 "8d4c645427350a5c1884e6fa08261aee6e97503d2123f4931ea1f7d85855a0d8"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.10.0/opener-darwin-x64.tar.gz"
      sha256 "a84e6a4a6be2b74bd6b6b0d20ee1c1259121272ea59f3a3028c6d678c986f4bb"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.10.0/opener-linux-arm64.tar.gz"
      sha256 "89ee900129b02e4065e3bddd8853d7b1c412a0d0fe605311a7633e427e79cbb1"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.10.0/opener-linux-x64.tar.gz"
      sha256 "b6b26c833fc4d352a87d0e086ce912df19cb8e8cb72ae8001ec43b7717885b81"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
