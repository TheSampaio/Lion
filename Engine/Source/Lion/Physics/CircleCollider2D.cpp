#include "Engine.h"
#include "CircleCollider2D.h"

#include <box2d/box2d.h>

#include <Lion/Core/Log.h>
#include <Lion/Logic/ComponentRegistry.h>
#include <Lion/Logic/Entity.h>
#include <Lion/Logic/Serializer.h>
#include <Lion/Physics/PhysicsWorld.h>
#include <Lion/Physics/RigidBody2D.h>

namespace Lion
{
	CircleCollider2D::CircleCollider2D(float32 radiusPixels,
		float32 density, float32 friction, float32 restitution, bool trigger)
		: mRadius(radiusPixels),
		mDensity(density), mFriction(friction), mRestitution(restitution), mTrigger(trigger)
	{
	}

	void CircleCollider2D::OnAwake()
	{
		RefreshShape();
	}

	void CircleCollider2D::RefreshShape()
	{
		RigidBody2D* body = GetOwner().GetComponent<RigidBody2D>();

		if (!body)
		{
			Log::Console(LogLevel::Error, "[CircleCollider2D] Requires a RigidBody2D on the same entity.");
			return;
		}

		PhysicsWorld::DestroyShape(mShapeId);

		// The radius is expressed in unscaled pixels; the owner's world scale is applied on top
		// (using the largest axis, so a non-uniform scale still yields a circle).
		const Vector scale = GetOwner().GetWorldScale();
		const float32 uniformScale = std::max(std::fabs(scale.x), std::fabs(scale.y));

		b2Circle circle;
		circle.center = { 0.0f, 0.0f };
		circle.radius = mRadius * uniformScale * PhysicsWorld::MetersPerPixel;

		b2ShapeDef shapeDef = b2DefaultShapeDef();
		shapeDef.density = mDensity;
		shapeDef.material.friction = mFriction;
		shapeDef.material.restitution = mRestitution;
		shapeDef.enableContactEvents = true;  // Required for Component::OnCollision callbacks.
		shapeDef.isSensor = mTrigger;
		shapeDef.enableSensorEvents = true;   // Box2D reports a visitor only when the visitor opts in too.

		// EnsureBody so the shape attaches correctly regardless of component order.
		mShapeId = b2CreateCircleShape(body->EnsureBody(), &shapeDef, &circle);
		PhysicsWorld::SetShapeLayers(mShapeId, mLayer, mCollidesWith);
	}

	void CircleCollider2D::SetLayer(int32 layer)
	{
		mLayer = std::clamp(layer, 0, PhysicsWorld::LayerCount - 1);
		PhysicsWorld::SetShapeLayers(mShapeId, mLayer, mCollidesWith);
	}

	void CircleCollider2D::SetCollidesWith(uint32 layers)
	{
		mCollidesWith = layers;
		PhysicsWorld::SetShapeLayers(mShapeId, mLayer, mCollidesWith);
	}

	void CircleCollider2D::OnDestroy()
	{
		PhysicsWorld::DestroyShape(mShapeId);
		mShapeId = {};
	}

	void CircleCollider2D::Serialize(Serializer& serializer) const
	{
		serializer.Write("radius", mRadius);
		serializer.Write("density", mDensity);
		serializer.Write("friction", mFriction);
		serializer.Write("restitution", mRestitution);
		serializer.Write("trigger", mTrigger);
		serializer.Write("layer", mLayer);
		serializer.Write("collidesWith", static_cast<int32>(mCollidesWith));  // The bit pattern, -1 for every layer.
	}

	void CircleCollider2D::Deserialize(const Serializer& serializer)
	{
		mRadius = serializer.ReadFloat("radius", 1.0f);
		mDensity = serializer.ReadFloat("density", 1.0f);
		mFriction = serializer.ReadFloat("friction", 0.2f);
		mRestitution = serializer.ReadFloat("restitution", 0.0f);
		mTrigger = serializer.ReadBool("trigger");
		mLayer = std::clamp(serializer.ReadInt("layer", 0), 0, PhysicsWorld::LayerCount - 1);
		mCollidesWith = static_cast<uint32>(serializer.ReadInt("collidesWith", -1));
	}

	LION_REGISTER_COMPONENT(CircleCollider2D)
}
