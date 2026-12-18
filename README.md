# Winamp Presence

Lightweight, unofficial Discord Rich Presence integration for Winamp Classic on Windows.

[English](README.md) · [Türkçe](README.tr.md)

## Features

- Displays your current song and artist as a **Listening** activity.
- Shows playback progress and paused status.
- Runs quietly in the system tray; optional launch at Windows startup.
- Single EXE (~23 KiB), using the Windows .NET Framework.
- No Discord user token, password, third-party libraries or direct network requests.
- Turkish user interface.

## Getting started

1. Download the executable from the repository's Releases page.
2. Open the Discord desktop client and enable activity sharing in its settings.
3. Play a track in Winamp Classic.
4. Launch Winamp Presence and click **Bağlan** (Connect).
5. Minimize to the system tray. Use **Çıkış** (Exit) in the tray menu to quit completely.

Optionally, create your own application in the [Discord Developer Portal](https://discord.com/developers/applications), enter its Application ID, and specify the key of an uploaded Rich Presence image. A client secret or user token is not necessary.

## Build from source

Requires Windows with .NET Framework 4.x and its C# compiler. Open PowerShell in the repository directory and run:

    powershell -NoProfile -File .\Build.ps1

The script builds the executable and runs local tests. Close Discord desktop clients before the mock IPC tests. The initial test run passed 17 checks.

## How it works

Winamp's window title and documented Windows IPC messages provide playback metadata. A local named pipe communicates with Discord's desktop RPC server using the Listening activity type.

The title and artist depend on the Winamp window caption format. Album artwork retrieval, Spotify's listening party feature, and an English interface are not implemented yet. Discord activity is shared according to your Discord settings; disconnect to stop sharing.

## License

MIT. This independent project is not affiliated with Winamp or Discord; their names and logos belong to their respective owners.

## API references

- [Discord RPC](https://github.com/discord/discord-api-docs/blob/main/developers/topics/rpc.mdx)
- [Winamp IPC header](https://github.com/hugovk/winamp/blob/master/wa_ipc.h)
