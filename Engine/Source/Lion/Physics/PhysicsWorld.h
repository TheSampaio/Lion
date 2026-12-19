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

		// Collision layers are bits of a 32-bit mask; a query passing AllLayers sees every collider.
		static constexpr int32 LayerCount = 32;
		static constexpr uint32 AllLayers = 0xFFFFFFFFu;

		explicit LION_API PhysicsWorld(const glm::vec2& gravity = { 0.0f, -9.81f });
		LION_API ~PhysicsWorld();

		PhysicsWorld(const PhysicsWorld&) = delete;
		PhysicsWorld& operator=(const PhysicsWorld&) = delete;

		// Sets the world gravity, in meters per second squared.
		LION_API void SetGravity(const glm::vec2& gravity);

		// Returns the current world gravity, in meters per second squared.
		LION_API glm::vec2 GetGravity() const;

		// Every query sees colliders, triggers included, on the 'layers' given, and skips inactive entities
		// and 'ignore'.

		// Casts a world-pixel segment and reports the closest hit.
		LION_API bool Raycast(const glm::vec2& origin, const glm::vec2& translation,
			PhysicsRaycastHit& hit, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;

		// Sweeps a box rotated by 'degrees', or a circle, along 'translation' and reports the closest hit:
		// the contact point on the shape hit, its normal, and the fraction of the translation travelled.
		// A shape already overlapping at the start is hit at fraction zero.
		LION_API bool CastBox(const glm::vec2& center, const glm::vec2& size, float32 degrees, const glm::vec2& translation,
			PhysicsRaycastHit& hit, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;
		LION_API bool CastCircle(const glm::vec2& center, float32 radius, const glm::vec2& translation,
			PhysicsRaycastHit& hit, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;

		// Collects the entities overlapping a world-pixel box, optionally rotated by 'degrees', or a circle,
		// each entity once. Clears 'results' first and keeps its capacity, so a caller reusing one buffer
		// does not allocate per query. Returns the count found.
		LION_API int32 OverlapBox(const glm::vec2& center, const glm::vec2& size,
			std::vector<Entity*>& results, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;
		LION_API int32 OverlapBox(const glm::vec2& center, const glm::vec2& size, float32 degrees,
			std::vector<Entity*>& results, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;
		LION_API int32 OverlapCircle(const glm::vec2& center, float32 radius,
			std::vector<Entity*>& results, const Entity* ignore = nullptr, uint32 layers = AllLayers) const;

		// Puts a shape on 'layer' (0-31) and lets it collide with the 'collidesWith' layers; invalid shapes
		// are ignored, so colliders call it whether or not their shape exists yet.
		static void SetShapeLayers(b2ShapeId shape, int32 layer, uint32 collidesWith);

		// Advances the simulation, syncs transforms and dispatches collisions.
		void Step(float32 deltaTime);

		// Native Box2D world handle, used by physics components to create bodies.
		b2WorldId GetWorldId() const { return mWorldId; }

		// Rigid bodies register themselves so the world can sync their transforms each step.
		void Register(RigidBody2D* body);
		void Unregister(RigidBody2D* body);

		// Destroy a shape, or a body with all its shapes, after noting every contact and trigger overlap the
		// destruction ends. Box2D reports those endings only once the shape is gone, when its owner can no
		// longer be named, so they are collected here and delivered by DispatchReleased.
		static void DestroyShape(b2ShapeId shape);
		static void DestroyBody(b2BodyId body);

		// Delivers the endings collected by DestroyShape/DestroyBody. The Scene calls it while the entities it
		// is removing are destroyed but still listed, so each departing entity can still be named; a departing
		// entity hears nothing itself. Callbacks may destroy more shapes; their endings are delivered too.
		void DispatchReleased();

		// Drops collected endings unheard, for a scene being cleared as a whole.
		void DiscardReleased() { mReleased.clear(); }

	private:
		enum class Ending : uint8 { Contact, ReleasedTrigger, OtherTrigger };

		// 'released' lost the shape; 'otherShape' is the surviving side's shape, checked before delivery.
		struct ReleasedContact
		{
			Entity* released;
			Entity* other;
			b2ShapeId otherShape;
			Ending ending;
		};

		b2WorldId mWorldId;
		float32 mAccumulator = 0.0f;
		std::vector<RigidBody2D*> mBodies;
		std::vector<ReleasedContact> mReleased;

		// Trigger overlaps whose enter was delivered, as (sensor, visitor) stored shape ids. Box2D offers no
		// lookup from a visitor to the sensors holding it, which a released visitor needs.
		std::vector<std::pair<uint64, uint64>> mOverlaps;

		void Release(b2ShapeId shape);
		void DispatchCollisions();
	};
}
