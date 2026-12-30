class Opener < Formula
  desc "CLI key vault that opens, runs, copies or sends what it stores"
  homepage "https://github.com/chkrishna2001/openertool"
  version "1.8.6"
  license "MIT"

  on_macos do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.6/opener-darwin-arm64.tar.gz"
      sha256 "ae535d93043af96f98499c78e98dfad73429d087aed15e1cf54aa856c76d38f2"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.6/opener-darwin-x64.tar.gz"
      sha256 "15e83f6c284a2b53f01246e3f8515a7662368811c991f9ece5dfefff40c41880"
    end
  end

  on_linux do
    on_arm do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.6/opener-linux-arm64.tar.gz"
      sha256 "00caf95acf0a14dc293166349d833b259fe9b7b3a604c5f34c632c382442abbf"
    end
    on_intel do
      url "https://github.com/chkrishna2001/openertool/releases/download/v1.8.6/opener-linux-x64.tar.gz"
      sha256 "97ec3bc6fdbfb8abd8cfa8a8e493acfd46fcf93123a06260fdef6138a6d75505"
    end
  end

  def install
    bin.install "o"
  end

  test do
    assert_match version.to_s, shell_output("#{bin}/o --version")
  end
end
