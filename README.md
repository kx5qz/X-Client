> [!CAUTION]
> Only download X-Client from the [releases page][repo-latest] of this repository.
> Any other site offering it isn't ours, so don't download from there.

<div align="center">

![][banner-light]
![][banner-dark]

![][badge-license]
![][badge-actions]
![][badge-downloads]
[![][badge-latest]][repo-latest]
![][badge-stars]

</div>

X-Client is a custom bootstrapper for Roblox. It comes with extra
settings for performance, accounts, servers and how everything looks.

This is a personal project. The code is here to look at, but pull requests aren't
open. If something is broken, [open an issue][repo-new-issue].

> [!NOTE]
> X-Client runs on **Windows 10 and newer.** On a Mac, try [AppleBlox][appleblox].
> On Linux, try [Sober][sober].

## Features

- Detailed server information using [RoValra][rovalra]'s API
- Account switcher: save your accounts and swap between them without typing your
  password. Logins stay on your PC, encrypted to your Windows user
- Pick the graphics card, CPU priority and CPU cores Roblox uses
- Run Roblox at a lower resolution, like 720p, for more FPS. Works together with
  Radeon Super Resolution and NVIDIA Image Scaling
- Overlay with FPS, CPU and GPU usage and temperature, and how many cores Roblox
  uses
- Find a server of a game in the region you want
- Get back into your game by itself after losing connection
- Playtime per game, FastFlag profiles, custom cursors and sounds
- Custom Discord status with your own text, pictures and buttons
- Support for Roblox Studio
- FastFlags editor with a list of every flag Roblox still allows
  - Flags that aren't on Roblox's allowlist only work in Roblox Studio.
    [Learn more][devforum-fflags]
- Global Basic Settings editor
  - Raise the FPS limit, change quality levels and more
- Cache cleaner, channel switcher and plenty more

## Building

You'll need Git and the .NET SDK, version 6 or newer.

```
git clone https://github.com/kx5qz/X-Client.git
cd X-Client
dotnet build X-Client.sln -c Release
```

## Special thanks

- [Valra](https://github.com/NotValra) for their API
- Everyone else whose work is in here. See the [license](LICENSE)

<div align="center">

![][repo-showcase-light]
![][repo-showcase-dark]

</div>

[banner-light]: Images/X-Client-Light.png#gh-light-mode-only
[banner-dark]:  Images/X-Client-Dark.png#gh-dark-mode-only

[badge-license]:   https://img.shields.io/github/license/kx5qz/X-Client?style=flat-square
[badge-actions]:   https://img.shields.io/github/actions/workflow/status/kx5qz/X-Client/ci-release.yml?branch=main&style=flat-square&label=builds
[badge-downloads]: https://img.shields.io/github/downloads/kx5qz/X-Client/latest/total?style=flat-square&color=981bfe
[badge-latest]:    https://img.shields.io/github/v/release/kx5qz/X-Client?style=flat-square&color=7a39fb
[badge-stars]:     https://img.shields.io/github/stars/kx5qz/X-Client?style=flat-square&color=dd9900

[repo-latest]:    https://github.com/kx5qz/X-Client/releases/latest
[repo-new-issue]: https://github.com/kx5qz/X-Client/issues/new/choose

[repo-showcase-dark]:  Images/Showcase-Dark.png#gh-dark-mode-only
[repo-showcase-light]: Images/Showcase-Light.png#gh-light-mode-only

[appleblox]: https://github.com/AppleBlox/appleblox
[sober]:     https://sober.vinegarhq.org
[rovalra]:   https://www.rovalra.com

[devforum-fflags]: https://devforum.roblox.com/t/allowlist-for-local-client-configuration-via-fast-flags/3966569
