class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.7"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.7/opener-darwin-arm64.tar.gz"
      sha256 "8b4668da0944d7f3e7830d8d6125b4fa98c105544bf54870a1492d84c3ad5b67"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.7/opener-darwin-x64.tar.gz"
      sha256 "2233042b0c4ef0bc4feabf4b25fd254da7baf88248c33c6dad299250ab7ef4a5"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.7/opener-linux-arm64.tar.gz"
      sha256 "ce2728f8fa7396a5899513399762aac378b7e0f05db6cc8f32689d0db90654e2"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.7/opener-linux-x64.tar.gz"
      sha256 "4005c5ad0713337c80000eb8a643308f71cbe930ee196765867431df1592f313"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
