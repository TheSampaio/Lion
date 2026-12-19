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

	bool PhysicsWorld::Raycast(const glm::vec2& origin, const glm::vec2& translation,
		PhysicsRaycastHit& hit, const Entity* ignore) const
	{
		hit = {};
		if (!std::isfinite(origin.x) || !std::isfinite(origin.y)
			|| !std::isfinite(translation.x) || !std::isfinite(translation.y)) return false;
		struct Context { PhysicsRaycastHit& hit; const Entity* ignore; bool found = false; } context{ hit, ignore };
		b2World_CastRay(mWorldId, { origin.x * MetersPerPixel, origin.y * MetersPerPixel },
			{ translation.x * MetersPerPixel, translation.y * MetersPerPixel }, b2DefaultQueryFilter(),
			[](b2ShapeId shape, b2Vec2 point, b2Vec2 normal, float fraction, void* user)
			{
				auto& context = *static_cast<Context*>(user);
				auto* entity = static_cast<Entity*>(b2Body_GetUserData(b2Shape_GetBody(shape)));
				if (!entity || entity == context.ignore || !entity->IsActive()) return -1.0f;
				context.hit = { entity, { point.x * PixelsPerMeter, point.y * PixelsPerMeter }, { normal.x, normal.y }, fraction };
				context.found = true;
				return fraction;
			}, &context);
		return context.found;
	}

	static int32 Overlap(b2WorldId world, const b2ShapeProxy& proxy, std::vector<Entity*>& results, const Entity* ignore)
	{
		struct Context { std::vector<Entity*>& results; const Entity* ignore; } context{ results, ignore };
		b2World_OverlapShape(world, &proxy, b2DefaultQueryFilter(), [](b2ShapeId shape, void* user)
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
		std::vector<Entity*>& results, const Entity* ignore) const
	{
		results.clear();
		if (!std::isfinite(center.x) || !std::isfinite(center.y) || !std::isfinite(size.x) || !std::isfinite(size.y)
			|| size.x <= 0.0f || size.y <= 0.0f) return 0;
		const glm::vec2 minimum = (center - size * 0.5f) * MetersPerPixel, maximum = (center + size * 0.5f) * MetersPerPixel;
		const b2Vec2 corners[] = { { minimum.x, minimum.y }, { maximum.x, minimum.y }, { maximum.x, maximum.y }, { minimum.x, maximum.y } };
		return Overlap(mWorldId, b2MakeProxy(corners, 4, 0.0f), results, ignore);
	}

	int32 PhysicsWorld::OverlapCircle(const glm::vec2& center, float32 radius,
		std::vector<Entity*>& results, const Entity* ignore) const
	{
		results.clear();
		if (!std::isfinite(center.x) || !std::isfinite(center.y) || !std::isfinite(radius) || radius <= 0.0f) return 0;
		const b2Vec2 point = { center.x * MetersPerPixel, center.y * MetersPerPixel };
		return Overlap(mWorldId, b2MakeProxy(&point, 1, radius * MetersPerPixel), results, ignore);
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
			Entity* sensor = ShapeOwner(sensors.beginEvents[i].sensorShapeId);
			Entity* visitor = ShapeOwner(sensors.beginEvents[i].visitorShapeId);
			if (sensor && visitor && sensor != visitor) sensor->EnterTrigger(*visitor);
		}

		for (int32 i = 0; i < sensors.endCount; ++i)
		{
			Entity* sensor = ShapeOwner(sensors.endEvents[i].sensorShapeId);
			Entity* visitor = ShapeOwner(sensors.endEvents[i].visitorShapeId);
			if (sensor && visitor && sensor != visitor) sensor->ExitTrigger(*visitor);
		}
	}
}
