class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.4"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.4/opener-darwin-arm64.tar.gz"
      sha256 "dfc140918eadd6ee866b5d22a25e8cbe603fc7e5da02a94c9edf5b203687fbdf"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.4/opener-darwin-x64.tar.gz"
      sha256 "878db7ed48a19f30b71fa1b949de8bae39e3af3f288a8febbc3ac6f55340f1f1"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.4/opener-linux-arm64.tar.gz"
      sha256 "0ec067dd6440c71d27a55df069566a92f7b615acd9f274a1f256ce9fb15f4f3c"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.4/opener-linux-x64.tar.gz"
      sha256 "0e17ea0493aaeb18198319f1d671162419c9b31c5b41b96dd45e9c4ea37a4f5b"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
