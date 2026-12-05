#include "HubGateway.hpp"
#include <cymcp/insight.hpp>
#ifdef CYMCP_HAS_CODE_MODE
#include <cymcp/code_mode.hpp>
#endif
#include <fstream>
#include <mutex>

namespace cyhub {
using namespace cymcp;
std::string categorized_name(const std::string& name) {
    if (name.starts_with("hub_")) return "hub." + name.substr(4);
    if (name.starts_with("op_")) return "repair." + name.substr(3);
    if (name.starts_with("cy_")) return "jobs." + name.substr(3);
    return name.find('.') == std::string::npos ? "app." + name : name;
}

namespace {
// Only paths explicitly selected by the host configuration become readable.
// The first read freezes an immutable bounded snapshot, including across chunks.
struct Document {
    std::filesystem::path path;
    std::size_t size;
    std::mutex mutex;
    std::shared_ptr<const std::string> snapshot;
    std::string read(std::size_t offset, std::size_t length, const CallContext& context) {
        context.cancellation.check();
        std::lock_guard lock(mutex);
        if (!snapshot) {
            std::ifstream stream(path, std::ios::binary);
            std::string bytes(size, '\0');
            if (!stream || !stream.read(bytes.data(), static_cast<std::streamsize>(size)) ||
                stream.peek() != std::char_traits<char>::eof())
                throw Error("DocumentUnavailable", "Configured documentation is unavailable or changed; reconnect.");
            context.cancellation.check();
            snapshot = std::make_shared<const std::string>(std::move(bytes));
        }
        return snapshot->substr(std::min(offset, size), length);
    }
};
}

Gateway::Gateway(std::shared_ptr<const Registry> operations, const Json& configuration) {
    CYMCP_INSIGHT_SCOPE("CyEngineHub/Gateway/Create");
    auto categorized = std::make_shared<Registry>(Policy::allow_all());
    for (const auto& definition : operations->describe()) {
        const auto original = definition.at("name").get<std::string>();
        categorized->add({categorized_name(original), definition.at("description").get<std::string>(),
            definition.at("inputSchema"), definition.value("outputSchema", Json::object()),
            definition.at("annotations").value("readOnlyHint", false),
            [operations, original](const Json& args, const CallContext& context) {
                return operations->invoke(original, args, context);
            }});
    }
    ToolGatewayOptions options;
    resources = std::make_shared<ResourceRegistry>(Policy::allow_all(), options.resources);
    const auto documentation = configuration.value("documentation", Json::object());
    if (documentation.value("enabled", false)) {
        for (const auto& entry : documentation.at("entries")) {
            DocumentationLink link;
            link.id = entry.at("id").get<std::string>();
            link.title = entry.at("title").get<std::string>();
            link.uri = entry.at("uri").get<std::string>();
            link.kind = entry.value("kind", "app");
            link.format = entry.value("format", "link");
            link.mime_type = entry.value("mimeType", "text/plain");
            link.description = entry.value("description", "");
            link.language = entry.value("language", "");
            link.version = entry.value("version", "");
            if (entry.contains("resourcePath")) {
                const auto utf8 = entry.at("resourcePath").get<std::string>();
                auto document = std::make_shared<Document>();
                document->path = std::filesystem::path(std::u8string(utf8.begin(), utf8.end()));
                if (!document->path.is_absolute())
                    throw Error("InvalidOptions", "Documentation resourcePath must be absolute.");
                document->size = std::filesystem::file_size(document->path);
                if (document->size > 4 * 1024 * 1024)
                    throw Error("InvalidOptions", "Documentation resource exceeds 4 MiB.");
                resources->add({link.uri, link.title, link.description, link.mime_type, document->size,
                    false, std::chrono::milliseconds{0},
                    [document](std::size_t offset, std::size_t length, const CallContext& context) {
                        return document->read(offset, length, context);
                    }});
            }
            options.documentation.push_back(std::move(link));
        }
        if (options.documentation.empty())
            throw Error("InvalidOptions", "Enabled documentation requires entries.");
    }
    if (configuration.value("codeMode", false)) {
#ifdef CYMCP_HAS_CODE_MODE
        CodeModeOptions code;
        code.gateway = std::move(options);
        tools = CodeModeGateway(categorized, code, resources).tools();
#else
        throw Error("Unsupported", "Code Mode requires a build with CYMCP_BUILD_CODE_MODE=ON.");
#endif
    } else tools = ToolGateway(categorized, options, resources).tools();
}
}
