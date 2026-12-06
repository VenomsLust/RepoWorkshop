# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Release binaries (`RepoWorkshop.exe`, `rw.exe`, their assemblies and the installer) are built from this repository's source by the [Release workflow](.github/workflows/release.yml) on GitHub-hosted runners and signed through SignPath. Every signing request is approved by hand.

## Team roles

- Committers and reviewers: [VenomsLust](https://github.com/VenomsLust)
- Approvers: [VenomsLust](https://github.com/VenomsLust)

Changes from anyone else are reviewed by a committer before they are merged.

## Privacy policy

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Repo Workshop runs `git` for the repositories you add; git contacts your remotes only for the fetch, pull and push actions you choose. The installer can install Git for Windows and WinMerge through winget, which downloads them from the internet, only if you leave those options selected.
