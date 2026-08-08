# NovaSix Ytdlp-UI

A desktop application for Windows that downloads videos and extracts audio from YouTube. The interface uses a dark theme and was designed to be simple and straightforward, without distractions.

This project is maintained by one person in their free time and is constantly being adjusted. The main motivation was to have a lightweight tool that works without relying on ad-filled websites and runs directly on the computer.

## Features

- Download YouTube videos in MP4 format (best available quality)
- Extract audio only, converting to MP3
- Choose the folder where the file will be saved
- View download progress
- Keep a simple history of what has been downloaded
- Interface with custom title bar and dark theme

## Essential dependency

This application will not work without **yt-dlp** & **ffmpeg**, which is the engine responsible for the entire download process. yt-dlp is a separate project, maintained by other people, and it is the core piece that makes this application possible. You can download it for free at:

https://github.com/yt-dlp/yt-dlp/releases
https://www.gyan.dev/ffmpeg/builds/

## How to use

1. Download the .zip file from the latest version in the Releases section
2. Extract it to any folder
3. Place `yt-dlp.exe` & `ffmpeg.exe` inside the `Tool` folder (the same structure that came in the .zip)
4. Run `ns_ytdlp_gui.exe`
5. Paste the video URL, choose the format, and click Download

## How to contribute

If you found a problem, want to suggest something, or wish to improve the code, feel free to open an issue or submit a pull request. All help is welcome.