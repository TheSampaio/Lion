#pragma once

namespace Lion
{
	struct Vector;
	class Entity;

	// A link from a component to another entity, saved with the scene or Assembly as that entity's place in the
	// file and linked again once every entity exists. It never keeps its target alive: a destroyed target reads
	// as none. A link to an entity outside what is saved together (another scene, a copied entity's old
	// neighbours, a scene entity from inside an Assembly) is not saved.
	struct EntityReference
	{
		std::weak_ptr<Entity> target;
		int32 savedIndex = -1;  // A loaded link not yet resolved; -1 when there is none.
	};

	// How a component describes its own fields — once.
	//
	// The engine reads that description twice: the scene file saves the fields from it, and the editor's
	// Inspector draws them from it. Two lists of the same fields drift the first time someone adds one to
	// only the list they were looking at; one list cannot.
	//
	// It is abstract for the same reason the Serializer is: whatever implements it — the JSON archive, the
	// Inspector — never crosses into the component's translation unit, and so never crosses the DLL
	// boundary into the game module.
	//
	// A component overrides Component::Reflect and names its fields:
	//
	//     void Movement::Reflect(Reflector& reflector)
	//     {
	//         reflector.Field("Speed", mSpeed);
	//         reflector.Field("Looping", mLooping);
	//     }
	class Reflector
	{
	public:
		virtual ~Reflector() = default;

		virtual void Field(const char8* name, float32& value) = 0;
		virtual void Field(const char8* name, int32& value) = 0;
		virtual void Field(const char8* name, bool& value) = 0;
		virtual void Field(const char8* name, std::string& value) = 0;
		virtual void Field(const char8* name, Vector& value) = 0;

		// Local 2D values use the same field identity without exposing an unused Z control.
		// The default adapts to Vector so existing custom Reflectors remain source-compatible.
		virtual LION_API void FieldVector2(const char8* name, float32& x, float32& y);

		// A field that names a file rather than holding a value. It is a string either way, but the editor
		// gives it a browse button and takes a drop from the Content Browser, which is the difference
		// between choosing a sprite and spelling one.
		virtual void FieldAsset(const char8* name, std::string& path) = 0;

		// A field holding one of a fixed set of names, such as a C# enum. It is stored by name, so reordering
		// the options never changes what a saved scene means; the editor offers the names in a combo. The
		// default adapts to the string Field, so existing custom Reflectors remain source-compatible.
		virtual LION_API void FieldChoice(const char8* name, std::string& value, const std::vector<std::string>& options);

		// A link to another entity. 'component' names a component the target must carry, empty for any entity.
		// The default ignores it, so existing custom Reflectors remain source-compatible.
		virtual LION_API void FieldEntity(const char8* name, EntityReference& value, const std::string& component);

		// A resizable list. A Reflector may change 'count'; the component then sizes its list to it and, when
		// this returns true, describes each element as an ordinary field named "name[index]" before calling
		// EndList. The defaults visit every element and change nothing.
		virtual LION_API bool BeginList(const char8* name, int32& count);
		virtual LION_API void EndList();
	};
}
