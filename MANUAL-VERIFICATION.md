# Verify and build the release archives

Open PowerShell in the folder containing `build_packages.py`. Use Python 3.13 as tested on the staging PC. These commands create a separate revision directory and preserve the previous archives.

```
py -3.13 -B build_packages.py --verify --output dist-v0.1.0-review
```

```
py -3.13 -B build_packages.py --plan
```

```
py -3.13 -B build_packages.py --output dist-v0.1.0-revised
```

```
py -3.13 -B build_packages.py --verify-source --output dist-v0.1.0-revised
```

For an independent checksum check, run this from the same folder. Stop and report any mismatch.

```
Get-Content -LiteralPath '.\dist-v0.1.0-revised\SHA256SUMS.txt' | ForEach-Object { $hash, $zip = $_ -split '  ', 2; $actual = (Get-FileHash -LiteralPath (Join-Path '.\dist-v0.1.0-revised' $zip) -Algorithm SHA256).Hash; if ($actual -ne $hash) { throw "SHA-256 mismatch for $zip" }; "SHA256 OK  $actual  $zip" }
```

If the revised directory already exists, run the source comparison and checksum checks without building over it. The Python verifier checks archive paths, CRC, internal file hashes and agreement with the staged source.

See [the verification record](VERIFICATION.md) for prior results and [the remaining release tests](RELEASE-TESTS.md) for installer and runtime checks. For local firmware builds, see the build section in `INSTALL.md` in the source tree. Compilation alone does not flash a device.
