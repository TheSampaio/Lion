#pragma once

#include <Lion/Logic/Reflector.h>

namespace Lion::ScriptingDetail
{
	// Native authoring cache. Its layout is not the interop wire format or a saved scene ABI.
	enum class FieldKind : int32 { Float, Int, Bool, String, Vector2, Choice, List, Entity };

	// More elements than any authored list needs, and few enough that a corrupt count cannot exhaust memory.
	constexpr int32 kMaxListLength = 4096;

	struct ScriptField
	{
		std::string name;
		FieldKind kind = FieldKind::Float;
		float32 number = 0.0f;
		int32 integer = 0;
		std::string text;
		float32 x = 0.0f;
		float32 y = 0.0f;
		std::vector<std::string> options;  // Choice names; 'text' holds the selected one.
		std::string component;             // A link's required component, empty for any entity.
		EntityReference reference;
		FieldKind elementKind = FieldKind::Float;  // A list's elements share its options and component.
		std::vector<ScriptField> elements;

		// A list's new element: its kind, with the first option chosen.
		ScriptField Element() const
		{
			ScriptField element;
			element.kind = elementKind;
			element.options = options;
			element.component = component;
			if (!options.empty()) element.text = options.front();
			return element;
		}
	};
}
