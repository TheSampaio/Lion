#include "Engine.h"
#include "Component.h"

#include <Lion/Logic/Entity.h>
#include <Lion/Logic/Reflector.h>
#include <Lion/Logic/Serializer.h>
#include <Lion/Math/Vector.h>

namespace Lion
{
	namespace
	{
		// The two halves of "a described field is a saved field": one Reflector hands each field to the
		// archive, the other takes it back out. The component never sees either of them — it names its
		// fields and the direction is somebody else's problem, which is the whole point of describing them.
		class WritingReflector : public Reflector
		{
		public:
			explicit WritingReflector(Serializer& serializer) : mSerializer(serializer) {}

			void Field(const char8* name, float32& value) override     { mSerializer.Write(name, value); }
			void Field(const char8* name, int32& value) override       { mSerializer.Write(name, value); }
			void Field(const char8* name, bool& value) override        { mSerializer.Write(name, value); }
			void Field(const char8* name, std::string& value) override { mSerializer.Write(name, value); }
			void FieldAsset(const char8* name, std::string& path) override { mSerializer.Write(name, path); }
			void FieldVector2(const char8* name, float32& x, float32& y) override
			{
				mSerializer.Write(std::string(name) + ".x", x);
				mSerializer.Write(std::string(name) + ".y", y);
			}

			// A vector is three numbers, and it is stored as three numbers: the archive is a flat map of
			// keys, so the shape of a field lives in the suffix rather than in a nested node.
			void Field(const char8* name, Vector& value) override
			{
				mSerializer.Write(std::string(name) + ".x", value.x);
				mSerializer.Write(std::string(name) + ".y", value.y);
				mSerializer.Write(std::string(name) + ".z", value.z);
			}

			// A link still waiting to be resolved keeps the place it was loaded with, so passing an entity
			// through text before its neighbours exist loses nothing.
			void FieldEntity(const char8* name, EntityReference& value, const std::string&) override
			{
				const auto target = value.target.lock();
				mSerializer.Write(name, target ? mSerializer.IndexOf(target.get()) : value.savedIndex);
			}

			bool BeginList(const char8* name, int32& count) override
			{
				mSerializer.Write(std::string(name) + ".count", count);
				return true;
			}

		private:
			Serializer& mSerializer;
		};

		class ReadingReflector : public Reflector
		{
		public:
			explicit ReadingReflector(const Serializer& serializer) : mSerializer(serializer) {}

			// The field's current value is its own fallback: a key the file never carried leaves whatever
			// the component was constructed with, which is what a default is for.
			void Field(const char8* name, float32& value) override     { value = mSerializer.ReadFloat(name, value); }
			void Field(const char8* name, int32& value) override       { value = mSerializer.ReadInt(name, value); }
			void Field(const char8* name, bool& value) override        { value = mSerializer.ReadBool(name, value); }
			void Field(const char8* name, std::string& value) override { value = mSerializer.ReadString(name, value); }
			void FieldAsset(const char8* name, std::string& path) override { path = mSerializer.ReadString(name, path); }
			void FieldVector2(const char8* name, float32& x, float32& y) override
			{
				x = mSerializer.ReadFloat(std::string(name) + ".x", x);
				y = mSerializer.ReadFloat(std::string(name) + ".y", y);
			}

			void Field(const char8* name, Vector& value) override
			{
				value.x = mSerializer.ReadFloat(std::string(name) + ".x", value.x);
				value.y = mSerializer.ReadFloat(std::string(name) + ".y", value.y);
				value.z = mSerializer.ReadFloat(std::string(name) + ".z", value.z);
			}

			// The target may not exist yet; LinkReferences resolves the place once every entity does.
			void FieldEntity(const char8* name, EntityReference& value, const std::string&) override
			{
				value.target.reset();
				value.savedIndex = mSerializer.ReadInt(name, -1);
			}

			bool BeginList(const char8* name, int32& count) override
			{
				count = std::max(mSerializer.ReadInt(std::string(name) + ".count", count), 0);
				return true;
			}

		private:
			const Serializer& mSerializer;
		};

		class LinkingReflector : public Reflector
		{
		public:
			explicit LinkingReflector(const std::vector<Reference<Entity>>& entities) : mEntities(entities) {}

			void Field(const char8*, float32&) override {}
			void Field(const char8*, int32&) override {}
			void Field(const char8*, bool&) override {}
			void Field(const char8*, std::string&) override {}
			void Field(const char8*, Vector&) override {}
			void FieldVector2(const char8*, float32&, float32&) override {}
			void FieldAsset(const char8*, std::string&) override {}
			void FieldChoice(const char8*, std::string&, const std::vector<std::string>&) override {}

			void FieldEntity(const char8*, EntityReference& value, const std::string&) override
			{
				if (value.savedIndex < 0)
					return;

				if (value.savedIndex < static_cast<int32>(mEntities.size()))
					value.target = mEntities[value.savedIndex];

				value.savedIndex = -1;
			}

		private:
			const std::vector<Reference<Entity>>& mEntities;
		};
	}

	void Reflector::FieldEntity(const char8*, EntityReference&, const std::string&)
	{
	}

	bool Reflector::BeginList(const char8*, int32&)
	{
		return true;
	}

	void Reflector::EndList()
	{
	}

	void Component::LinkReferences(const std::vector<Reference<Entity>>& entities)
	{
		LinkingReflector reflector(entities);
		Reflect(reflector);
	}

	void Reflector::FieldChoice(const char8* name, std::string& value, const std::vector<std::string>&)
	{
		Field(name, value);
	}

	void Reflector::FieldVector2(const char8* name, float32& x, float32& y)
	{
		Vector value(x, y, 0.0f);
		Field(name, value);
		x = value.x;
		y = value.y;
	}

	Reference<Transform> Component::GetTransform() const
	{
		return mOwner->GetTransform();
	}

	void Component::Serialize(Serializer& serializer) const
	{
		// Describing a field hands out a reference to it, so a const walk is not one Reflect can do. The
		// cast is safe and stays here: writing a field's value out does not change it, and this is the one
		// place that knows that.
		WritingReflector reflector(serializer);
		const_cast<Component*>(this)->Reflect(reflector);
	}

	void Component::Deserialize(const Serializer& serializer)
	{
		ReadingReflector reflector(serializer);
		Reflect(reflector);
	}
}
