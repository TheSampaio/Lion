@ECHO OFF
:: Builds the Lion MCP server, lion-mcp.exe, beside the editor of a configuration:
:: Build\Bin\<configuration>\Mcp. It needs the .NET 10 SDK; without one the server is skipped, the way C#
:: authoring is, and the native tools still build.
::
:: Usage:  Scripts\BuildMcp.bat [Debug|Release|Shipping]   (defaults to Debug)

SETLOCAL
SET CONFIG=%~1
IF "%CONFIG%"=="" SET CONFIG=Debug
SET DOTNET_CONFIG=%CONFIG%
IF "%CONFIG%"=="Shipping" SET DOTNET_CONFIG=Release

CD /D "%~dp0.."

WHERE dotnet >NUL 2>NUL
IF ERRORLEVEL 1 (
    ECHO [Lion] The .NET SDK was not found; the MCP server was not built.
    EXIT /B 0
)
dotnet --list-sdks | findstr /B "10." >NUL
IF ERRORLEVEL 1 (
    ECHO [Lion] The .NET 10 SDK was not found; the MCP server was not built.
    EXIT /B 0
)

ECHO [Lion] Building the MCP server (%CONFIG%)...
dotnet build Mcp\Lion.Mcp.csproj -c %DOTNET_CONFIG% -o "Build\Bin\%CONFIG%\Mcp" --nologo -v:minimal --ignore-failed-sources -p:NuGetAudit=false || EXIT /B 1
ENDLOCAL
EXIT /B 0
