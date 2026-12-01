# HLS Strm for Jellyfin

Allows Jellyfin to direct play remote HLS (.m3u8) streams from .strm files. Works around a [Jellyfin bug](https://github.com/jellyfin/jellyfin/issues/17400) that forces transcoding.

## Features
- Keeps library scans and metadata refreshes from contacting remote stream servers
- Checks the remote stream only when playback starts
- Reads stream duration from .nfo files
- Supports direct play where possible, and direct stream on Jellyfin Web (no re-encoding)

## Requirements

- Jellyfin 12.x

> This plugin works well with my fork of [ytdlp2STRM](https://github.com/sylphaenos/ytdlp2STRM),
> which pre-writes all expected metadata to NFO files, including duration (required) and chapter images.

## Installation

1. Add the manifest to the Plugin Repository in Jellyfin: `https://raw.githubusercontent.com/sylphaenos/jellyfin-hls-strm/main/manifest.json`
1. Install the now-available HLS Strm plugin.
1. Restart your Jellyfin server.

## Settings
Open Dashboard → Plugins → HLS Strm.

- **URL pattern**: a regular expression for HLS links that have no `.m3u8` in them. The default `^/[^/]+/direct/[^/.]+/?$` matches ytdlp2STRM links such as `/youtube/direct/ID`. Leave it empty to turn it off. URLs with `.m3u8` in the path always match.
- **Assumed video bitrate (Mbps)**: used only when the stream gives no video bitrate. Default 8. It must be lower than your clients' bitrate limit, or Jellyfin re-encodes the video.

## Building from Source
Requires the .NET 10 SDK, or Docker:

    docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:10.0 \
      dotnet publish Jellyfin.Plugin.HlsStrm.csproj -c Release -o out

## AI Usage
I'm an experienced software developer who is new to C#. I used AI chatbot tools to help develop this plugin. All of it was carefully directed and reviewed by me, a human.
