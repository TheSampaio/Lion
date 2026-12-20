#pragma once

#include <filesystem>
#include <string>

// Managed project tooling, not gameplay. Uses the installed SDK without requiring engine sources.
namespace ProjectScripting
{
	bool HasSources(const std::filesystem::path& project);
	std::filesystem::path AssemblyPath(const std::filesystem::path& project, const std::string& configuration);
	bool Build(const std::filesystem::path& project, const std::string& configuration,
		const std::filesystem::path& sdkDirectory, std::string& output, std::string& error);

	// Called on the engine thread before deserializing authored scenes. Loads a private assembly copy
	// and keeps managed lifecycle dormant until Play; no C# source means no .NET dependency.
	bool Load(const std::filesystem::path& project, const std::string& configuration,
		const std::filesystem::path& sdkDirectory, std::string& error);
	void Unload();

	// Swaps the running C# catalog for the freshly compiled one in place, during Play, keeping the scene
	// and the state managed instances can carry. On failure the running build keeps playing.
	bool Reload(const std::filesystem::path& project, const std::string& configuration, std::string& error);

	// Packages the SDK, the scripts compiled in 'configuration' and an app-local .NET runtime from the installed
	// SDK. Only Shipping leaves the scripts' symbols behind; a development player keeps them for stack traces.
	bool PackPlayer(const std::filesystem::path& project, const std::string& configuration,
		const std::filesystem::path& sdkDirectory, const std::filesystem::path& destination,
		std::string& runtimeVersion, std::string& error);
}
