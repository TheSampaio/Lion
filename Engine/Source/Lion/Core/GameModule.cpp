#include "Engine.h"
#include "GameModule.h"

#include <Lion/Core/DynamicLibrary.h>
#include <Lion/Core/Log.h>
#include <Lion/Logic/ComponentRegistry.h>
#include <Lion/Logic/Entity.h>
#include <Lion/Logic/Scene.h>
#include <Lion/Logic/SceneSerializer.h>

namespace Lion
{
	bool LoadGameModule(DynamicLibrary& module, const std::string& path)
	{
		ComponentRegistry::BeginModule();

		const bool loaded = module.Load(path);

		ComponentRegistry::EndModule();

		return loaded;
	}

	void UnloadGameModule(DynamicLibrary& module)
	{
		ComponentRegistry::UnloadModule();
		module.Unload();
	}

	struct DetachedComponents::State
	{
		struct Entry
		{
			Reference<Entity> owner;
			size_t index = 0;  // Its place among the owner's components.
			std::string type;
			std::string fields;
			bool enabled = true;
		};

		std::vector<Reference<Entity>> entities;  // The scene's entities, in order, for entity links.
		std::vector<Entry> entries;
	};

	DetachedComponents::DetachedComponents() : mState(MakeScope<State>()) {}
	DetachedComponents::~DetachedComponents() = default;
	DetachedComponents::DetachedComponents(DetachedComponents&& other) noexcept = default;
	DetachedComponents& DetachedComponents::operator=(DetachedComponents&& other) noexcept = default;

	size_t DetachedComponents::GetCount() const
	{
		return mState ? mState->entries.size() : 0;
	}

	DetachedComponents DetachModuleComponents(Scene& scene)
	{
		DetachedComponents detached;
		DetachedComponents::State& state = *detached.mState;
		state.entities.assign(scene.GetEntities().begin(), scene.GetEntities().end());

		for (const auto& entity : state.entities)
		{
			const auto& components = entity->GetComponents();
			for (size_t index = 0; index < components.size(); index++)
			{
				const Component& component = *components[index];
				if (ComponentRegistry::IsModuleComponent(component.GetTypeName()))
					state.entries.push_back({ entity, index, component.GetTypeName(),
						SceneSerializer::SerializeComponentToString(component, state.entities), component.IsEnabled() });
			}
		}

		// From the back, so every recorded place before it still holds the component it names.
		for (auto entry = state.entries.rbegin(); entry != state.entries.rend(); ++entry)
			entry->owner->RemoveComponent(entry->owner->GetComponents()[entry->index].get());

		return detached;
	}

	int32 ReattachModuleComponents(DetachedComponents& detached)
	{
		if (!detached.mState)
			return 0;

		DetachedComponents::State& state = *detached.mState;
		int32 missing = 0;
		std::vector<Component*> restored;
		restored.reserve(state.entries.size());

		// In order, so each place is free again by the time its component returns to it.
		for (const auto& entry : state.entries)
		{
			Component* component = entry.owner->AddComponentByName(entry.type);
			if (!component)
			{
				Log::Console(LogLevel::Warning, LION_FORMAT_TEXT("[GameModule] '{}' is no longer in the game module; '{}' lost it.",
					entry.type, entry.owner->GetName()));
				missing++;
				continue;
			}

			const int32 last = static_cast<int32>(entry.owner->GetComponents().size()) - 1;
			entry.owner->MoveComponent(last, std::min(static_cast<int32>(entry.index), last));
			SceneSerializer::DeserializeComponentFromString(*component, entry.fields);
			component->SetEnabled(entry.enabled);
			component->LinkReferences(state.entities);
			restored.push_back(component);
		}

		// The scene is running, so each one wakes as a component added to it would; nothing else wakes again.
		for (Component* component : restored)
			component->OnAwake();

		state.entries.clear();
		state.entities.clear();
		return missing;
	}
}
