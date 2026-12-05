#include <cymcp/mcp.hpp>
#include <atomic>
#include <cstdlib>
#include <cstring>
#include <iostream>
#include <stdexcept>

#if defined(_WIN32)
#define HUB_IMPORT extern "C" __declspec(dllimport)
#else
#define HUB_IMPORT extern "C"
#endif
using namespace cymcp;
using Invoke = const char* (*)(const char*, const char*, const Cancellation*);
using Release = void (*)(const char*);
HUB_IMPORT void* cyhub_mcp_registry(const char*, Invoke, Release);
HUB_IMPORT void cyhub_mcp_registry_destroy(void*);
HUB_IMPORT void* cyhub_mcp_http_start(const void*, int, int, int*);
HUB_IMPORT const char* cyhub_mcp_http_token(const void*);
HUB_IMPORT void cyhub_mcp_http_stop(void*);
HUB_IMPORT const char* cyhub_mcp_runtime();
HUB_IMPORT const char* cyhub_mcp_last_error();

namespace {
void check(bool ok, const char* message) {
    if (!ok) throw std::runtime_error(message);
}
std::atomic_int calls{0};
const char* invoke(const char*, const char*, const Cancellation*) {
    const auto result = Json{{"result", {{"calls", ++calls}}}}.dump();
    auto* copy = static_cast<char*>(std::malloc(result.size() + 1));
    if (copy) std::memcpy(copy, result.c_str(), result.size() + 1);
    return copy;
}
void release(const char* value) { std::free(const_cast<char*>(value)); }
struct RegistryOwner {
    void* handle;
    ~RegistryOwner() { cyhub_mcp_registry_destroy(handle); }
};
struct ServerOwner {
    void* handle;
    ~ServerOwner() { cyhub_mcp_http_stop(handle); }
};
HttpResponse request(const std::string& url, const std::string& method = "GET",
                     const std::string& body = "", const std::string& token = "",
                     const std::map<std::string, std::string>& extra = {}) {
    HttpRequest req;
    req.url = url;
    req.method = method;
    req.body = body;
    req.timeout = std::chrono::seconds(10);
    req.headers = extra;
    if (method == "POST") req.headers["Content-Type"] = "application/json";
    if (!token.empty()) req.headers["Authorization"] = "Bearer " + token;
    return HttpClient().perform(req);
}
Json discovery_json(const LocalMcpDiscovery& found) {
    return {{"status", found.status == LocalMcpStatus::active ? "active" :
                        found.status == LocalMcpStatus::authentication_required ? "authentication_required" : "unverified"},
            {"name", found.name}, {"version", found.version}, {"advertised", found.advertised}};
}
}
int main(int argc, char** argv) {
    std::string phase = "initialization";
    try {
        if (argc == 3 && std::string_view(argv[1]) == "--probe") {
            const auto result = probe_local_mcp(argv[2], {}, std::chrono::seconds(2));
            std::cout << discovery_json(result).dump() << '\n';
            return result.status == LocalMcpStatus::unverified ? 1 : 0;
        }
        const auto runtime = Json::parse(cyhub_mcp_runtime());
        check(runtime.at("version") == "0.8.0" && runtime.at("revision") == CYHUB_CYMCP_REVISION,
              "Loaded bridge differs from the pinned SDK");
        const auto definitions = Json::array({{{"name", "write_probe"}, {"description", "Exercise host callback"},
            {"inputSchema", {{"type", "object"}, {"additionalProperties", false}}},
            {"outputSchema", {{"type", "object"}, {"properties", {{"calls", {{"type", "integer"}}}}}, {"required", {"calls"}}}},
            {"annotations", {{"readOnlyHint", false}}}}});
        RegistryOwner registry{cyhub_mcp_registry(definitions.dump().c_str(), invoke, release)};
        check(registry.handle != nullptr, "SDK registry failed");
        for (int profile = 0; profile < 4; ++profile) {
            int port = 0;
            ServerOwner server{cyhub_mcp_http_start(registry.handle, profile, 0, &port)};
            if (!server.handle) throw std::runtime_error(cyhub_mcp_last_error());
            const std::string token = cyhub_mcp_http_token(server.handle);
            const bool protected_profile = profile >= 2;
            check(token.empty() != protected_profile, "Profile token mismatch");
            const auto base = "http://127.0.0.1:" + std::to_string(port);
            phase = "profile " + std::to_string(profile) + " advertisement";
            const auto metadata = request(base + "/.well-known/cymcp");
            check(metadata.status == 200, "Public advertisement requires authentication");
            const Json expected = {{"protocol", "mcp"}, {"path", "/mcp"}, {"name", "cyenginehub"},
                                   {"version", "0.8.0"}, {"requiresToken", protected_profile}};
            check(Json::parse(metadata.body) == expected, "Advertisement contains wrong identity, policy or extra data");
            check(metadata.headers.at("cache-control") == "no-store", "Advertisement can be cached");
            check(request(base + "/.well-known/cymcp", "GET", "", "wrong").status == 200,
                  "Advertisement must ignore invalid credentials");
            check(request(base + "/.well-known/cymcp", "GET", "", "", {{"Origin", "https://example.test"}}).status == 403,
                  "Advertisement bypasses loopback browser guard");
            phase = "profile " + std::to_string(profile) + " discovery";
            const auto found = probe_local_mcp(base + "/mcp", {}, std::chrono::seconds(10));
            check(found.status == (protected_profile ? LocalMcpStatus::authentication_required : LocalMcpStatus::active),
                  "SDK probe misidentifies profile");
            check(found.name == "cyenginehub" && found.version == "0.8.0", "SDK probe loses identity");
            if (protected_profile) check(found.advertised, "Protected identity is not advertised");
            const std::string ping = R"({"jsonrpc":"2.0","id":1,"method":"ping"})";
            check(request(base + "/v1", "POST", ping).status == (protected_profile ? 401 : 200),
                  "/v1 authentication changed");
            check(request(base + "/v1", "POST", ping, token).status == 200, "/v1 no longer handles SDK requests");
            check(request(base + "/mcp", "POST", "{}", token).status == 400, "/mcp accepts non-MCP SDK commands");
            if (protected_profile) {
                check(request(base + "/mcp", "POST", ping).status == 401, "Tokenless MCP bypass");
                check(request(base + "/mcp", "POST", ping, "wrong").status == 401, "Invalid MCP token accepted");
            }
            phase = "profile " + std::to_string(profile) + " SDK client";
            McpClient client(base + "/mcp", token);
            client.connect();
            check(client.list_tools().size() == 5, "SDK client did not receive the discovery gateway");
            auto discovered = client.call_tool("cy_tools_search", {{"view", "categories"}});
            check(discovered.at("structuredContent").at("total_functions") == 1, "Gateway lost host catalogue");
            auto schema = client.call_tool("cy_tools_describe", {{"name", "app.write_probe"}});
            check(schema.at("structuredContent").contains("outputSchema"), "Gateway lost output schema");
            const auto before = calls.load();
            auto result = client.call_tool("cy_tools_call", {{"name", "app.write_probe"}, {"arguments", Json::object()}});
            check(!result.value("isError", false) && calls.load() == before + 1, "SDK blocks host operation");
            result = client.call_tool("write_probe", Json::object());
            check(!result.value("isError", false) && calls.load() == before + 2, "Legacy operation lost compatibility");
            std::cout << "PASS profile " << profile << ": public identity, SDK probe, /mcp, /v1, host callback\n";
        }
        return 0;
    } catch (const std::exception& error) {
        std::cerr << phase << ": " << error.what() << '\n';
        return 1;
    }
}
