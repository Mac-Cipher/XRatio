# XRatio for Linux x64

This package includes .NET. It runs on glibc-based x64 desktops such as Ubuntu
22.04 or later, Debian 12 or later and Fedora, with X11 or XWayland. ARM64 and
Alpine are not supported.

## Install and start

Download the `.tar.gz` archive and its `.sha256` file from
https://github.com/Mac-Cipher/XRatio/releases, then run:

```sh
sha256sum -c XRatio-*-linux-x64.tar.gz.sha256
tar -xzf XRatio-*-linux-x64.tar.gz
cd XRatio-*-linux-x64
./XRatio
```

Run XRatio as your normal user, without sudo. If it does not start on Debian or
Ubuntu, install the missing desktop libraries:

```sh
sudo apt install libx11-6 libice6 libsm6 libfontconfig1 ca-certificates '^libicu[0-9]+$'
```

Settings are stored in `~/.config/XRatio`. Starting XRatio again shows the
window that is already running.

## Notification area

Closing the window keeps XRatio running in the notification area when your
desktop has one: KDE Plasma, Ubuntu, Cinnamon, XFCE, or GNOME with the
AppIndicator extension. Without one, closing the window exits XRatio. If the
notification area disappears while XRatio is hidden, its window comes back.

## HTTPS trackers

In **Platform**, confirm CA trust and choose **Trust CA and enable**. Linux asks
for an administrator password through polkit (`pkexec`). Only the public
certificate is added to the system. Its private key stays in your profile and is
readable by you only. Never share it.

This works on Debian, Ubuntu, Fedora and their derivatives, and applies to every
user of the computer. Restart your torrent client afterwards. Flatpak and Snap
applications may use their own certificates: import the `.crt` file from
`~/.config/XRatio/tls` in that case. Never disable certificate verification.

**Remove CA trust** removes the certificate from the system, keeps a copy of the
public file in `/var/lib/xratio/removed-ca`, and deletes the private key.

## Updates

XRatio tells you when a new Linux version is available and opens the download in
your browser. Close XRatio, check the SHA-256 and extract the new archive. Your
settings are kept.
