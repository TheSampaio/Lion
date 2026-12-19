#pragma once

#include <Lion/Logic/Component.h>

#include <box2d/id.h>

namespace Lion
{
	// Rectangular collision shape attached to the owner's RigidBody2D.
	//
	// Requires a RigidBody2D on the same entity, attached before this collider (so the body
	// already exists when the shape is created). The size is given in pixels and converted to
	// meters internally. Contact events are enabled so actors receive OnCollision callbacks; a trigger
	// collider has no physical response and reports overlap through OnTriggerEnter/OnTriggerExit instead.
	class BoxCollider2D : public Component
	{
	public:
		LION_API BoxCollider2D(float32 widthPixels = 0.0f, float32 heightPixels = 0.0f,
			float32 density = 1.0f, float32 friction = 0.2f, float32 restitution = 0.0f, bool trigger = false);

		// A shape hangs on a body; there is nothing to attach it to without one.
		LION_REQUIRES("RigidBody2D");

		void OnAwake() override;
		void OnDestroy() override;
		void Serialize(Serializer& serializer) const override;
		void Deserialize(const Serializer& serializer) override;

		// Configuration accessors (used by serialization).
		float32 GetWidth() const { return mWidth; }
		float32 GetHeight() const { return mHeight; }
		float32 GetDensity() const { return mDensity; }
		float32 GetFriction() const { return mFriction; }
		float32 GetRestitution() const { return mRestitution; }
		bool IsTrigger() const { return mTrigger; }

		// Collision layer (0-31) of this shape, and the layers it collides with. Two shapes touch only when
		// each one's layer is in the other's mask; queries filter on layer alone. Both apply live.
		int32 GetLayer() const { return mLayer; }
		uint32 GetCollidesWith() const { return mCollidesWith; }
		LION_API void SetLayer(int32 layer);
		LION_API void SetCollidesWith(uint32 layers);

		// Configuration mutators (used by the editor Inspector; applied when the shape is created).
		void SetWidth(float32 value) { mWidth = value; }
		void SetHeight(float32 value) { mHeight = value; }
		void SetDensity(float32 value) { mDensity = value; }
		void SetFriction(float32 value) { mFriction = value; }
		void SetRestitution(float32 value) { mRestitution = value; }
		void SetTrigger(bool value) { mTrigger = value; }

		// Rebuilds the native shape after a runtime Transform scale change.
		LION_API void RefreshShape();

	private:
		float32 mWidth;
		float32 mHeight;
		float32 mDensity;
		float32 mFriction;
		float32 mRestitution;
		bool mTrigger;
		int32 mLayer = 0;
		uint32 mCollidesWith = 0xFFFFFFFFu;

		b2ShapeId mShapeId{};
	};
}
