#pragma once

#include <Lion/Scripting/ScriptField.h>

namespace Lion
{
	class CSharpScript;
	class Entity;
	class Scene;

	// Optional process-wide managed gameplay host. All operations require the engine thread.
	// Native games do not initialize this host and have no .NET runtime dependency.
	class CSharpRuntime final
	{
	public:
		// Initializes Lion.Engine.dll from an absolute directory using an explicit hostfxr library.
		// Failure leaves native gameplay operational and reports the reason through error.
		static LION_API bool Initialize(const std::string& managedDirectory,
			const std::string& hostfxrPath, std::string& error);

		// Discovers public, concrete Behaviour types with parameterless constructors in an assembly.
		static LION_API bool LoadAssembly(const std::string& assemblyPath, std::string& error);

		// Replaces the game assembly loaded from previousPath with assemblyPath while gameplay keeps running.
		// Native scenes, entities, components and physics are untouched; each managed instance of the old
		// assembly is recreated from the new one without OnAwake and keeps every field it can safely carry.
		// On failure the previous assembly and its instances stay loaded and error explains why.
		static LION_API bool ReloadAssembly(const std::string& previousPath, const std::string& assemblyPath, std::string& error);

		// Releases managed instances and native lifetime tokens; the process .NET runtime stays loaded.
		static LION_API bool Shutdown(std::string& error);
		static LION_API bool IsInitialized();

		// Tools keep gameplay dormant during authoring, then activate it before rebuilding the Play scene.
		// Native hosts default to active. Returns false when called from another thread.
		static LION_API bool SetGameplayActive(bool active);
		static LION_API bool IsGameplayActive();

		// Most recent script/host failure, retained even when the game's logging is disabled.
		static LION_API const std::string& GetLastError();

	private:
		friend CSharpScript;
		friend Entity;
		friend Scene;

		static uint64 CreateInstance(Entity& entity, const std::string& typeName, uint32& callbacks);
		static void Invoke(uint64 instance, int32 callback, float32 deltaTime = 0.0f);
		// Phase: 0 collision begin, 1 collision end, 2 trigger enter, 3 trigger exit.
		static void Contact(uint64 instance, Entity& other, int32 phase);
		static bool UpdatesWhenPaused(uint64 instance);
		static void FlushComponentRemovals();
		static void DestroyInstance(uint64 instance);
		static void InvalidateEntity(Entity& entity);
		static void InvalidateScene(Scene& scene);
		static bool GetFields(const std::string& typeName, std::vector<ScriptingDetail::ScriptField>& fields);
		static bool ReadFields(uint64 instance, std::vector<ScriptingDetail::ScriptField>& fields);
		static bool WriteFields(uint64 instance, const std::vector<ScriptingDetail::ScriptField>& fields);
	};
}
