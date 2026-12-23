#include "Engine.h"
#include "PhysicsWorld.h"

#include <box2d/box2d.h>

#include <Lion/Logic/Entity.h>
#include <Lion/Physics/RigidBody2D.h>

namespace Lion
{
	// Simulate at a fixed rate, independent of the render frame rate.
	static constexpr float32 fixedTimeStep = 1.0f / 60.0f;
	static constexpr int32 subStepCount = 4;
	static constexpr int32 maxStepsPerFrame = 5;  // Avoids the "spiral of death" on long frames.

	PhysicsWorld::PhysicsWorld(const glm::vec2& gravity)
	{
		b2WorldDef worldDef = b2DefaultWorldDef();
		worldDef.gravity = { gravity.x, gravity.y };

		mWorldId = b2CreateWorld(&worldDef);
		b2World_SetUserData(mWorldId, this);
	}

	PhysicsWorld::~PhysicsWorld()
	{
		b2DestroyWorld(mWorldId);
	}

	void PhysicsWorld::SetGravity(const glm::vec2& gravity)
	{
		b2World_SetGravity(mWorldId, { gravity.x, gravity.y });
	}

	glm::vec2 PhysicsWorld::GetGravity() const
	{
		const b2Vec2 gravity = b2World_GetGravity(mWorldId);
		return { gravity.x, gravity.y };
	}

	void PhysicsWorld::Step(float32 deltaTime)
	{
		mAccumulator += deltaTime;

		int32 steps = 0;

		while (mAccumulator >= fixedTimeStep && steps < maxStepsPerFrame)
		{
			b2World_Step(mWorldId, fixedTimeStep, subStepCount);
			mAccumulator -= fixedTimeStep;
			steps++;

			DispatchCollisions();
		}

		// Drop leftover time when we hit the step cap so it cannot accumulate forever.
		if (steps == maxStepsPerFrame)
			mAccumulator = 0.0f;

		// Push the simulated body transforms back onto their entities.
		for (RigidBody2D* body : mBodies)
			body->SyncTransform();
	}

	// Box2D applies both masks to queries. This category is reserved for query participation,
	// so a shape's public collision mask exclusively controls physical contacts.
	static constexpr uint64_t kQueryCategory = uint64_t(1) << PhysicsWorld::LayerCount;

	static b2QueryFilter LayerFilter(uint32 layers)
	{
		return { kQueryCategory, static_cast<uint64_t>(layers) };
	}

	static bool IsFinite(const glm::vec2& value)
	{
		return std::isfinite(value.x) && std::isfinite(value.y);
	}

	static b2Vec2 ToMeters(const glm::vec2& pixels)
	{
		return { pixels.x * PhysicsWorld::MetersPerPixel, pixels.y * PhysicsWorld::MetersPerPixel };
	}

	// A box proxy in world meters, centered and rotated by 'degrees'.
	static b2ShapeProxy BoxProxy(const glm::vec2& center, const glm::vec2& size, float32 degrees)
	{
		const glm::vec2 half = size * 0.5f * PhysicsWorld::MetersPerPixel;
		const b2Vec2 corners[] = { { -half.x, -half.y }, { half.x, -half.y }, { half.x, half.y }, { -half.x, half.y } };
		return b2MakeOffsetProxy(corners, 4, 0.0f, ToMeters(center), b2MakeRot(glm::radians(degrees)));
	}

	struct ClosestHit
	{
		PhysicsRaycastHit& hit;
		const Entity* ignore;
		bool found = false;
	};

	// Keeps the closest hit on an active entity; returning the fraction clips the cast there, -1 skips a shape.
	static float ReportClosest(b2ShapeId shape, b2Vec2 point, b2Vec2 normal, float fraction, void* user)
	{
		auto& context = *static_cast<ClosestHit*>(user);
		auto* entity = static_cast<Entity*>(b2Body_GetUserData(b2Shape_GetBody(shape)));
		if (!entity || entity == context.ignore || !entity->IsActive()) return -1.0f;
		context.hit = { entity, { point.x * PhysicsWorld::PixelsPerMeter, point.y * PhysicsWorld::PixelsPerMeter }, { normal.x, normal.y }, fraction };
		context.found = true;
		return fraction;
	}

	bool PhysicsWorld::Raycast(const glm::vec2& origin, const glm::vec2& translation,
		PhysicsRaycastHit& hit, const Entity* ignore, uint32 layers) const
	{
		hit = {};
		if (!IsFinite(origin) || !IsFinite(translation)) return false;
		ClosestHit context{ hit, ignore };
		b2World_CastRay(mWorldId, ToMeters(origin), ToMeters(translation), LayerFilter(layers), ReportClosest, &context);
		return context.found;
	}

	bool PhysicsWorld::CastBox(const glm::vec2& center, const glm::vec2& size, float32 degrees, const glm::vec2& translation,
		PhysicsRaycastHit& hit, const Entity* ignore, uint32 layers) const
	{
		hit = {};
		if (!IsFinite(center) || !IsFinite(size) || !IsFinite(translation) || !std::isfinite(degrees)
			|| size.x <= 0.0f || size.y <= 0.0f) return false;
		const b2ShapeProxy proxy = BoxProxy(center, size, degrees);
		ClosestHit context{ hit, ignore };
		b2World_CastShape(mWorldId, &proxy, ToMeters(translation), LayerFilter(layers), ReportClosest, &context);
		return context.found;
	}

	bool PhysicsWorld::CastCircle(const glm::vec2& center, float32 radius, const glm::vec2& translation,
		PhysicsRaycastHit& hit, const Entity* ignore, uint32 layers) const
	{
		hit = {};
		if (!IsFinite(center) || !IsFinite(translation) || !std::isfinite(radius) || radius <= 0.0f) return false;
		const b2Vec2 point = ToMeters(center);
		const b2ShapeProxy proxy = b2MakeProxy(&point, 1, radius * MetersPerPixel);
		ClosestHit context{ hit, ignore };
		b2World_CastShape(mWorldId, &proxy, ToMeters(translation), LayerFilter(layers), ReportClosest, &context);
		return context.found;
	}

	static int32 Overlap(b2WorldId world, const b2ShapeProxy& proxy, std::vector<Entity*>& results, const Entity* ignore, uint32 layers)
	{
		struct Context { std::vector<Entity*>& results; const Entity* ignore; } context{ results, ignore };
		b2World_OverlapShape(world, &proxy, LayerFilter(layers), [](b2ShapeId shape, void* user)
		{
			auto& context = *static_cast<Context*>(user);
			auto* entity = static_cast<Entity*>(b2Body_GetUserData(b2Shape_GetBody(shape)));
			// An entity with several shapes is reported once.
			if (entity && entity != context.ignore && entity->IsActive()
				&& std::find(context.results.begin(), context.results.end(), entity) == context.results.end())
				context.results.push_back(entity);
			return true;
		}, &context);
		return static_cast<int32>(results.size());
	}

	int32 PhysicsWorld::OverlapBox(const glm::vec2& center, const glm::vec2& size,
		std::vector<Entity*>& results, const Entity* ignore, uint32 layers) const
	{
		return OverlapBox(center, size, 0.0f, results, ignore, layers);
	}

	int32 PhysicsWorld::OverlapBox(const glm::vec2& center, const glm::vec2& size, float32 degrees,
		std::vector<Entity*>& results, const Entity* ignore, uint32 layers) const
	{
		results.clear();
		if (!IsFinite(center) || !IsFinite(size) || !std::isfinite(degrees) || size.x <= 0.0f || size.y <= 0.0f) return 0;
		return Overlap(mWorldId, BoxProxy(center, size, degrees), results, ignore, layers);
	}

	int32 PhysicsWorld::OverlapCircle(const glm::vec2& center, float32 radius,
		std::vector<Entity*>& results, const Entity* ignore, uint32 layers) const
	{
		results.clear();
		if (!IsFinite(center) || !std::isfinite(radius) || radius <= 0.0f) return 0;
		const b2Vec2 point = ToMeters(center);
		return Overlap(mWorldId, b2MakeProxy(&point, 1, radius * MetersPerPixel), results, ignore, layers);
	}

	void PhysicsWorld::SetShapeLayers(b2ShapeId shape, int32 layer, uint32 collidesWith)
	{
		if (!b2Shape_IsValid(shape))
			return;

		b2Filter filter = b2Shape_GetFilter(shape);
		filter.categoryBits = uint64_t(1) << std::clamp(layer, 0, LayerCount - 1);
		filter.maskBits = kQueryCategory | collidesWith;
		b2Shape_SetFilter(shape, filter);
	}

	void PhysicsWorld::Register(RigidBody2D* body)
	{
		mBodies.push_back(body);
	}

	void PhysicsWorld::Unregister(RigidBody2D* body)
	{
		mBodies.erase(std::remove(mBodies.begin(), mBodies.end(), body), mBodies.end());
	}

	// User data is the owning entity. An end event may name a shape destroyed during the step; its
	// entity can already be gone, so an invalid shape is never dereferenced.
	static Entity* ShapeOwner(b2ShapeId shape)
	{
		return b2Shape_IsValid(shape) ? static_cast<Entity*>(b2Body_GetUserData(b2Shape_GetBody(shape))) : nullptr;
	}

	void PhysicsWorld::DestroyShape(b2ShapeId shape)
	{
		if (!b2Shape_IsValid(shape))
			return;

		if (auto* world = static_cast<PhysicsWorld*>(b2World_GetUserData(b2Shape_GetWorld(shape))))
			world->Release(shape);

		b2DestroyShape(shape, true);
	}

	void PhysicsWorld::DestroyBody(b2BodyId body)
	{
		if (!b2Body_IsValid(body))
			return;

		if (auto* world = static_cast<PhysicsWorld*>(b2World_GetUserData(b2Body_GetWorld(body))))
		{
			b2ShapeId shapes[16];
			std::vector<b2ShapeId> many;
			const int32 count = b2Body_GetShapeCount(body);
			b2ShapeId* list = shapes;
			if (count > 16) { many.resize(count); list = many.data(); }
			b2Body_GetShapes(body, list, count);
			for (int32 index = 0; index < count; index++)
				world->Release(list[index]);
		}

		b2DestroyBody(body);
	}

	void PhysicsWorld::Release(b2ShapeId shape)
	{
		Entity* owner = ShapeOwner(shape);
		if (!owner)
			return;

		// Touching contacts end for both sides.
		static std::vector<b2ContactData> contacts;
		contacts.resize(static_cast<size_t>(b2Shape_GetContactCapacity(shape)));
		const int32 contactCount = b2Shape_GetContactData(shape, contacts.data(), static_cast<int32>(contacts.size()));
		for (int32 index = 0; index < contactCount; index++)
		{
			const b2ContactData& contact = contacts[index];
			const b2ShapeId otherShape = B2_ID_EQUALS(contact.shapeIdA, shape) ? contact.shapeIdB : contact.shapeIdA;
			if (Entity* other = ShapeOwner(otherShape); other && other != owner)
				mReleased.push_back({ owner, other, otherShape, Ending::Contact });
		}

		// Overlaps end whichever side of a trigger the shape was on.
		const uint64 key = b2StoreShapeId(shape);
		for (size_t index = 0; index < mOverlaps.size();)
		{
			const auto [sensor, visitor] = mOverlaps[index];
			if (sensor != key && visitor != key) { index++; continue; }

			const b2ShapeId otherShape = b2LoadShapeId(sensor == key ? visitor : sensor);
			if (Entity* other = ShapeOwner(otherShape))
				mReleased.push_back({ owner, other, otherShape, sensor == key ? Ending::ReleasedTrigger : Ending::OtherTrigger });

			mOverlaps[index] = mOverlaps.back();
			mOverlaps.pop_back();
		}
	}

	void PhysicsWorld::DispatchReleased()
	{
		// Index, not iterator: a callback may destroy more shapes and append their endings.
		for (size_t index = 0; index < mReleased.size(); index++)
		{
			const ReleasedContact ended = mReleased[index];

			// A survivor whose own shape is gone since was destroyed too, or rebuilt its shape and will be told
			// afresh; either way there is no one left to tell.
			if (!b2Shape_IsValid(ended.otherShape))
				continue;

			const bool releasedHears = !ended.released->mDestroying;
			switch (ended.ending)
			{
				case Ending::Contact:
					if (releasedHears) ended.released->EndCollision(*ended.other);
					ended.other->EndCollision(*ended.released);
					break;
				case Ending::ReleasedTrigger:
					if (releasedHears) ended.released->ExitTrigger(*ended.other);
					break;
				case Ending::OtherTrigger:
					ended.other->ExitTrigger(*ended.released);
					break;
			}
		}

		mReleased.clear();
	}

	void PhysicsWorld::DispatchCollisions()
	{
		// Both sides hear about a contact, and each entity hands it to its own components — whichever
		// of them care.
		const b2ContactEvents contacts = b2World_GetContactEvents(mWorldId);
		for (int32 i = 0; i < contacts.beginCount; ++i)
		{
			Entity* entityA = ShapeOwner(contacts.beginEvents[i].shapeIdA);
			Entity* entityB = ShapeOwner(contacts.beginEvents[i].shapeIdB);
			if (entityA && entityB) { entityA->Collide(*entityB); entityB->Collide(*entityA); }
		}

		for (int32 i = 0; i < contacts.endCount; ++i)
		{
			Entity* entityA = ShapeOwner(contacts.endEvents[i].shapeIdA);
			Entity* entityB = ShapeOwner(contacts.endEvents[i].shapeIdB);
			if (entityA && entityB) { entityA->EndCollision(*entityB); entityB->EndCollision(*entityA); }
		}

		// A trigger is one-sided: only the sensor's owner is told who entered or left it.
		const b2SensorEvents sensors = b2World_GetSensorEvents(mWorldId);
		for (int32 i = 0; i < sensors.beginCount; ++i)
		{
			const b2SensorBeginTouchEvent& event = sensors.beginEvents[i];
			Entity* sensor = ShapeOwner(event.sensorShapeId);
			Entity* visitor = ShapeOwner(event.visitorShapeId);
			if (!sensor || !visitor || sensor == visitor)
				continue;

			mOverlaps.emplace_back(b2StoreShapeId(event.sensorShapeId), b2StoreShapeId(event.visitorShapeId));
			sensor->EnterTrigger(*visitor);
		}

		// An exit pairs with a delivered enter; one already delivered by Release finds nothing to end.
		for (int32 i = 0; i < sensors.endCount; ++i)
		{
			const b2SensorEndTouchEvent& event = sensors.endEvents[i];
			const std::pair<uint64, uint64> key{ b2StoreShapeId(event.sensorShapeId), b2StoreShapeId(event.visitorShapeId) };
			const auto found = std::find(mOverlaps.begin(), mOverlaps.end(), key);
			if (found == mOverlaps.end())
				continue;

			*found = mOverlaps.back();
			mOverlaps.pop_back();
			Entity* sensor = ShapeOwner(event.sensorShapeId);
			Entity* visitor = ShapeOwner(event.visitorShapeId);
			if (sensor && visitor) sensor->ExitTrigger(*visitor);
		}
	}
}
