#pragma once

#include <optional>

// Command-line services for tools that build games without the editor's window, such as the Lion MCP
// server and CI scripts. Each prints its answer to standard output and is over before a window opens:
//
//     Lion.exe --create-project <location> <name>    scaffolds a project the way the Project Manager does
//     Lion.exe --describe-components                 the engine components' scene fields, as JSON
//     Lion.exe --unseal <file>                       the plain text of a sealed or unsealed asset
namespace AgentCommands
{
	// The process exit code when the command line asked for one of these, or nothing.
	std::optional<int> RunFromCommandLine();
}
