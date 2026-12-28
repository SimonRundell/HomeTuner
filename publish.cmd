@echo off
rem Builds HomeTuner as one self-contained .exe in the publish folder. Needs the .NET 10 SDK.
cd /d "%~dp0"
dotnet publish src\HomeTuner.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
