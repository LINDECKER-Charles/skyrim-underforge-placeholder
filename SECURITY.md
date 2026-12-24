# Security policy

Report a vulnerability privately through GitHub:
**[Report a vulnerability](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/security/advisories/new)**. Do not open a public issue or a Nexus Mods post, and never
attach game files.

You will get an answer within 7 days. Please keep the issue private until a fixed version is published, or for 90 days
after that answer, whichever comes first.

In scope: the plugin and the Papyrus scripts of the mod, the tool that builds them, and the release archives. The mod
runs no binary, and the sources of its scripts ship with it. Skyrim and other mods are out of scope.

Only the [latest release](https://github.com/LINDECKER-Charles/skyrim-underforge-placeholder/releases/latest) gets fixes. Each one comes with `SHA256SUMS.txt`: download it next to the
archive, then run `sha256sum -c SHA256SUMS.txt`.
