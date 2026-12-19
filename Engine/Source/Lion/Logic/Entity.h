#pragma once

#include <Lion/Logic/Component.h>
#include <Lion/Math/Transform.h>

namespace Lion
{
	class PhysicsWorld;
	class Scene;
	class SceneSerializer;
	class AssemblySerializer;

	// The engine's game object: a name, a Transform, and the components attached to it.
	//
	// An Entity is not derived from — it is composed. Everything an entity is beyond a position in the
	// world comes from its components, which is why this class is final: a trait added by subclassing
	// would be one the editor cannot list, the scene cannot save and another entity cannot reuse.
	class Entity final
	{
	public:
		LION_API Entity();
		LION_API ~Entity() = default;

		Entity(const Entity&) = delete;
		Entity& operator=(const Entity&) = delete;

		// Process-unique runtime id (not serialized). Used by the editor for pixel-perfect picking:
		// the id is written into the framebuffer's entity-id attachment and read back on click.
		LION_API int32 GetId() const { return mId; }

		// The entity's display name (shown in the editor Hierarchy and saved to scenes).
		LION_API const std::string& GetName() const { return mName; }
		LION_API void SetName(const std::string& name) { mName = name; }

		// A folder is a purely organizational entity: it holds no components and keeps an identity
		// transform, so grouping entities under it never moves them.
		LION_API bool IsFolder() const { return mIsFolder; }
		LION_API void SetFolder(bool value) { mIsFolder = value; }

		// Whether the entity takes part in the simulation at all: a disabled one is neither updated nor
		// drawn, and neither is anything under it. Enabling is inherited, so an entity is only really
		// running when nothing above it is switched off (IsActive).
		LION_API bool IsEnabled() const { return mEnabled; }
		LION_API void SetEnabled(bool value);
		LION_API bool IsActive() const;

		// Whether the entity is drawn. This is *only* about being seen: a hidden entity still updates,
		// still collides, still runs its components — it is invisible, not switched off. Both the editor's
		// eye and the game's own code set this. Visibility is inherited, so hiding a hierarchy root also
		// hides everything under it.
		LION_API bool IsVisible() const { return mVisible; }
		LION_API void SetVisible(bool value) { mVisible = value; }
		LION_API bool IsVisibleInHierarchy() const;

		// Returns the scene that currently owns this entity (null while detached).
		LION_API Reference<Scene> GetScene() const { return mScene; }

		// A non-empty resource-relative path means this entity is an instance of an Assembly. The Assembly
		// owns its authored definition; the scene owns this instance's placement and visibility.
		LION_API bool IsAssemblyInstance() const { return !mAssemblyPath.empty(); }
		LION_API const std::string& GetAssemblyPath() const { return mAssemblyPath; }
		LION_API void SetAssemblyPath(const std::string& path)
		{
			if (mAssemblyPath.empty() && !path.empty())
				mAssemblySourceTransform = *mTransform;

			mAssemblyPath = path;
		}

		// Authored root Transform used as the origin for this instance's relative scene placement.
		LION_API const Transform& GetAssemblySourceTransform() const { return mAssemblySourceTransform; }

		// Returns the entity's Transform, always present and never null. Its position/rotation/scale
		// are LOCAL to the parent; use the world accessors below for the composed transform.
		LION_API Reference<Transform> GetTransform() const { return mTransform; }

		// Parent/child hierarchy. Children inherit their parent's transform.
		LION_API Entity* GetParent() const { return mParent; }
		LION_API const std::vector<Entity*>& GetChildren() const { return mChildren; }

		// Reparents this entity. By default the world transform is preserved (the local one is
		// rebased); pass keepWorldTransform = false to link the parent and leave the local transform
		// untouched, as deserialization does. Ignored when it would create a cycle.
		LION_API void SetParent(Entity* parent, bool keepWorldTransform = true);

		// True when 'other' is somewhere up this entity's parent chain.
		LION_API bool IsDescendantOf(const Entity* other) const;

		// World-space transform, composed through the parent chain (rotation in degrees, one turn on the
		// plane).
		LION_API Vector2 GetWorldPosition() const;
		LION_API float32 GetWorldRotation() const;
		LION_API Vector2 GetWorldScale() const;

		// Assign a world-space transform; the local transform is derived from the parent's.
		LION_API void SetWorldPosition(const Vector2& position);
		LION_API void SetWorldRotation(float32 degrees);
		LION_API void SetWorldScale(const Vector2& scale);

		// Requests removal of this entity from its scene (deferred to the end of the frame).
		LION_API void RemoveFromScene();

		// Creates a component of type T, attaches it to this entity and returns it.
		template<typename T, typename... Args>
		T* AddComponent(Args&&... args)
		{
			static_assert(std::is_base_of_v<Component, T>, "T must derive from Component.");

			auto component = MakeScope<T>(std::forward<Args>(args)...);
			T* raw = component.get();
			RegisterComponent(std::move(component), std::type_index(typeid(T)));
			return raw;
		}

		// Creates a component from its registered type name (see LION_REGISTER_COMPONENT), attaches it,
		// and returns it — or nullptr when the name is unknown. This is how components whose type is
		// not known at compile time (user-defined ones, or anything driven by data) get added, so it
		// backs both scene deserialization and the editor's component picker.
		LION_API Component* AddComponentByName(const std::string& name);

		// Returns the attached component of type T, or nullptr when absent.
		template<typename T>
		T* GetComponent() const
		{
			return static_cast<T*>(FindComponent(std::type_index(typeid(T))));
		}

		// Returns whether a component of type T is attached.
		template<typename T>
		bool HasComponent() const
		{
			return FindComponent(std::type_index(typeid(T))) != nullptr;
		}

		// The same question asked by registered name, which is how a component states what it requires
		// without knowing the other one's header (see LION_REQUIRES).
		LION_API bool HasComponentByName(const std::string& name) const;

		// Removes the attached component of type T, if any.
		template<typename T>
		void RemoveComponent()
		{
			UnregisterComponent(std::type_index(typeid(T)));
		}

		// Attached components in their stored order (i.e. the order they were added). The editor
		// draws them in this order and can reorder them.
		LION_API const std::vector<Scope<Component>>& GetComponents() const { return mComponents; }

		// Removes a specific component instance (used by the editor's per-component remove button).
		LION_API void RemoveComponent(Component* component);

		// Moves the component at 'from' to index 'to', shifting the others (editor drag-to-reorder).
		LION_API void MoveComponent(int32 from, int32 to);

		friend Scene;
		friend PhysicsWorld;
		friend SceneSerializer;
		friend AssemblySerializer;

	private:
		const int32 mId;
		bool mIsFolder = false;
		bool mEnabled = true;
		bool mVisible = true;
		bool mDestroying = false;  // Set once its components are destroyed, while the scene still lists it.
		std::string mName = "Entity";
		std::string mAssemblyPath;
		Transform mAssemblySourceTransform;
		Reference<Transform> mTransform;
		Reference<Scene> mScene;

		// Non-owning: the Scene owns every entity, so a parent never outlives its children's removal.
		Entity* mParent = nullptr;
		std::vector<Entity*> mChildren;

		std::vector<Scope<Component>> mComponents;
		std::unordered_map<std::type_index, Component*> mComponentLookup;

		// Unlinks this entity from its parent and orphans its children, without touching transforms.
		// Used by the Scene when an entity is destroyed, so no dangling pointers remain.
		void DetachFromHierarchy();

		// Component storage helpers (kept out of line to keep the templates thin).
		LION_API void RegisterComponent(Scope<Component> component, std::type_index type,
			const std::string& registeredName = {});
		LION_API Component* FindComponent(std::type_index type) const;
		LION_API void UnregisterComponent(std::type_index type);

		// Lifecycle dispatchers invoked by the Scene, and the contact one invoked by the PhysicsWorld:
		// each hands the call to every component attached.
		void Awake();
		void Destroy();
		void UpdateBegin(bool paused = false);
		void Update(bool paused = false);
		void UpdateEnd(bool paused = false);
		void Render();
		void Collide(Entity& other);
		void EndCollision(Entity& other);
		void EnterTrigger(Entity& other);
		void ExitTrigger(Entity& other);
		void DispatchContact(Entity& other, void (Component::*callback)(Entity&));
	};
}
