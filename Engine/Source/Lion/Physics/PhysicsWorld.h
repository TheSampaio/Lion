#pragma once

#include <box2d/id.h>

namespace Lion
{
	class RigidBody2D;
	class Entity;
	struct PhysicsRaycastHit
	{
		Entity* entity = nullptr;
		glm::vec2 position{ 0.0f }, normal{ 0.0f };
		float32 fraction = 0.0f;
	};

	// Owns and drives a Box2D simulation for a Scene.
	//
	// The engine works in pixels while Box2D works in meters, so a fixed pixels-per-meter scale
	// bridges the two. The world advances with a fixed time step (decoupled from the frame rate),
	// then synchronizes body transforms back to their entities and dispatches contact events.
	class PhysicsWorld
	{
	public:
		// Conversion between engine pixels and Box2D meters.
		static constexpr float32 PixelsPerMeter = 100.0f;
		static constexpr float32 MetersPerPixel = 1.0f / PixelsPerMeter;

		explicit LION_API PhysicsWorld(const glm::vec2& gravity = { 0.0f, -9.81f });
		LION_API ~PhysicsWorld();

		PhysicsWorld(const PhysicsWorld&) = delete;
		PhysicsWorld& operator=(const PhysicsWorld&) = delete;

		// Sets the world gravity, in meters per second squared.
		LION_API void SetGravity(const glm::vec2& gravity);

		// Returns the current world gravity, in meters per second squared.
		LION_API glm::vec2 GetGravity() const;

		// Casts a world-pixel segment, optionally excluding the caller's own body.
		LION_API bool Raycast(const glm::vec2& origin, const glm::vec2& translation,
			PhysicsRaycastHit& hit, const Entity* ignore = nullptr) const;

		// Collects the active entities whose colliders (triggers included) overlap an axis-aligned world-pixel
		// box or a circle, each entity once, optionally excluding 'ignore'. Clears 'results' first and keeps
		// its capacity, so a caller reusing one buffer does not allocate per query. Returns the count found.
		LION_API int32 OverlapBox(const glm::vec2& center, const glm::vec2& size,
			std::vector<Entity*>& results, const Entity* ignore = nullptr) const;
		LION_API int32 OverlapCircle(const glm::vec2& center, float32 radius,
			std::vector<Entity*>& results, const Entity* ignore = nullptr) const;

		// Advances the simulation, syncs transforms and dispatches collisions.
		void Step(float32 deltaTime);

		// Native Box2D world handle, used by physics components to create bodies.
		b2WorldId GetWorldId() const { return mWorldId; }

		// Rigid bodies register themselves so the world can sync their transforms each step.
		void Register(RigidBody2D* body);
		void Unregister(RigidBody2D* body);

	private:
		b2WorldId mWorldId;
		float32 mAccumulator = 0.0f;
		std::vector<RigidBody2D*> mBodies;

		void DispatchCollisions();
	};
}
