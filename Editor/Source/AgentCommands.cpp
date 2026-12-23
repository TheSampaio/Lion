#include "EditorPch.h"
#include "AgentCommands.h"

#include "Projects.h"

#include <Lion/Core/CommandLine.h>
#include <Lion/Core/Vault.h>
#include <Lion/Core/Version.h>
#include <Lion/Logic/Component.h>
#include <Lion/Logic/ComponentRegistry.h>
#include <Lion/Logic/Reflector.h>
#include <Lion/Logic/SceneSerializer.h>

#include <nlohmann/json.hpp>

#include <cstdio>
#include <fcntl.h>
#include <fstream>
#include <io.h>
#include <sstream>

namespace AgentCommands
{
	namespace
	{
		using Json = nlohmann::json;

		// Records what Reflect says about each field: its kind, and the options of a choice. The values a
		// scene stores come from Serialize instead, which built-in components override with their own keys.
		class FieldCatalog final : public Lion::Reflector
		{
		public:
			Json fields = Json::array();

			void Field(const Lion::char8* name, Lion::float32&) override { Add(name, "float"); }
			void Field(const Lion::char8* name, Lion::int32&) override { Add(name, "int"); }
			void Field(const Lion::char8* name, bool&) override { Add(name, "bool"); }
			void Field(const Lion::char8* name, std::string&) override { Add(name, "string"); }
			void Field(const Lion::char8* name, Lion::Vector&) override { Add(name, "vector3"); }
			void FieldVector2(const Lion::char8* name, Lion::float32&, Lion::float32&) override { Add(name, "vector2"); }
			void FieldAsset(const Lion::char8* name, std::string&) override { Add(name, "asset"); }

			void FieldChoice(const Lion::char8* name, std::string&, const std::vector<std::string>& options) override
			{
				Add(name, "choice")["options"] = options;
			}

			void FieldEntity(const Lion::char8* name, Lion::EntityReference&, const std::string& component) override
			{
				Json& field = Add(name, "entity");
				if (!component.empty())
					field["component"] = component;
			}

			// The element kinds of a list are not walked: an empty list describes none.
			bool BeginList(const Lion::char8* name, Lion::int32&) override
			{
				Add(name, "list");
				return false;
			}

		private:
			Json& Add(const Lion::char8* name, const Lion::char8* kind)
			{
				fields.push_back({ { "name", name }, { "kind", kind } });
				return fields.back();
			}
		};

		int DescribeComponents()
		{
			Json components = Json::object();

			for (const std::string& name : Lion::ComponentRegistry::GetNames())
			{
				const Lion::Scope<Lion::Component> component = Lion::ComponentRegistry::Create(name);
				if (!component)
					continue;

				FieldCatalog catalog;
				component->Reflect(catalog);

				Json entry = { { "defaults", Json::parse(Lion::SceneSerializer::SerializeComponentToString(*component, {}), nullptr, false) } };
				if (!catalog.fields.empty())
					entry["fields"] = std::move(catalog.fields);
				if (const std::vector<std::string> required = component->GetRequiredComponents(); !required.empty())
					entry["requires"] = required;
				components[name] = std::move(entry);
			}

			const std::string text = Json({ { "engine", Lion::kVersion }, { "components", std::move(components) } }).dump();
			std::fputs(text.c_str(), stdout);
			return 0;
		}

		int Unseal(const std::string& path)
		{
			std::ifstream input(path, std::ios::binary);
			if (!input)
			{
				std::fprintf(stderr, "Could not open '%s'.\n", path.c_str());
				return 1;
			}

			std::stringstream buffer;
			buffer << input.rdbuf();
			const std::string text = Lion::Vault::Unseal(buffer.str());
			_setmode(_fileno(stdout), _O_BINARY);
			std::fwrite(text.data(), 1, text.size(), stdout);
			return 0;
		}

		int CreateProject(const std::string& location, const std::string& name)
		{
			std::string error;
			const std::filesystem::path folder = Projects::CreateOnDisk(name, std::filesystem::absolute(location), error);
			if (folder.empty())
			{
				std::fprintf(stderr, "%s\n", error.c_str());
				return 1;
			}

			std::fprintf(stdout, "%s\n", folder.generic_string().c_str());
			return 0;
		}
	}

	std::optional<int> RunFromCommandLine()
	{
		using Lion::CommandLine;

		const int count = CommandLine::GetCount();
		if (count < 2)
			return std::nullopt;

		const std::string& command = CommandLine::Get(1);

		if (count == 2 && command == "--describe-components")
			return DescribeComponents();
		if (count == 3 && command == "--unseal")
			return Unseal(CommandLine::Get(2));
		if (count == 4 && command == "--create-project")
			return CreateProject(CommandLine::Get(2), CommandLine::Get(3));

		return std::nullopt;
	}
}
