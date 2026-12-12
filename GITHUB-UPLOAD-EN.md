# Publish ADB Connect 1.10.1 through GitHub
1. Upload the contents of release/v1.10.1/Source to a release branch, preserving folders and .gitignore. Do not upload bin, obj, tmp, publish or release output directories into the code tree.
2. Review and merge into main. Create tag v1.10.1 from the merged main commit.
3. Create a stable release named ADB Connect 1.10.1 and paste RELEASE-NOTES-1.10.1.md.
4. Upload these seven files from release/v1.10.1:
   - ADB-Connect-1.10.1-x64-Setup.exe
   - ADB-Connect-1.10.1-x86-Setup.exe
   - ADB-Connect-1.10.1-x64-Portable.zip
   - ADB-Connect-1.10.1-x86-Portable.zip
   - ffmpeg-9.1.tar.xz
   - ffmpeg-7.1.1.tar.xz
   - SHA256SUMS.txt
5. Use GitHub's automatic Source code ZIP/TAR.GZ. No extra application Source.zip is required or included in this checksum list.
6. Verify all upload names, select Latest (not Pre-release), and publish. Keep names unchanged so the in-app updater can select the right package.

Builds are unsigned; signing needs a valid code-signing certificate. Installer creation and checksums are verified locally, but do not imply a full hardware or elevated-upgrade test matrix.



