#include <cymcp/mcp.hpp>
#include <cymcp/insight.hpp>
#include <fstream>
#include <iostream>
#include <set>
#if CYMCP_INSIGHT_ENABLED
#include <CyInsightLib/Trace.hpp>
#endif
#if defined(_WIN32)
#define HUB_IMPORT extern "C" __declspec(dllimport)
#else
#define HUB_IMPORT extern "C"
#endif
using namespace cymcp;
using Invoke = const char* (*)(const char*, const char*, const Cancellation*);
HUB_IMPORT void* cyhub_insight_start(const char*);
HUB_IMPORT void cyhub_insight_stop(void*);
HUB_IMPORT void* cyhub_mcp_registry_configured(const char*, Invoke, void (*)(const char*), const char*);
HUB_IMPORT void cyhub_mcp_registry_destroy(void*);
HUB_IMPORT void* cyhub_mcp_session(const void*);
HUB_IMPORT void cyhub_mcp_session_destroy(void*);
HUB_IMPORT const char* cyhub_mcp_handle(void*, const char*);
namespace {
thread_local std::string returned;
const char* echo(const char*, const char*, const Cancellation*) {
    returned = R"({"result":{"value":"CYHUB_PRIVATE_RESULT"}})";
    return returned.c_str();
}
void release(const char*) {}
void check(bool value, const char* message) { if (!value) throw std::runtime_error(message); }
#if CYMCP_INSIGHT_ENABLED
struct Visitor : cyi::TraceVisitor {
    std::set<std::string> sites;
    void Site(const cyi::SiteInfo& site) override { sites.insert(site.name); }
    void Event(const cyi::TraceEvent& event) override {
        check(event.payload.empty(), "Trace contains application payload");
        check(event.text.find("CYHUB_PRIVATE") == std::string::npos, "Trace contains private text");
    }
};
#endif
}
int main() {
    try {
        const auto file = std::filesystem::current_path() / "cyhub-insight.cytrace";
        const auto utf8 = file.u8string();
        auto* capture = cyhub_insight_start(std::string(utf8.begin(), utf8.end()).c_str());
#if CYMCP_INSIGHT_ENABLED
        check(capture != nullptr, "Application-owned capture did not start");
        {
            const auto definitions = Json::array({{{"name", "hub_private"}, {"description", "CYHUB_PRIVATE_DESCRIPTION"},
                {"inputSchema", {{"type", "object"}}}, {"outputSchema", {{"type", "object"}}}}});
            Json configuration = {{"documentation", {{"enabled", true}, {"entries", Json::array({
                {{"id", "guide"}, {"title", "CYHUB_PRIVATE_TITLE"}, {"uri", "app://docs/CYHUB_PRIVATE_LINK"}}})}}}};
#ifdef CYMCP_HAS_CODE_MODE
            configuration["codeMode"] = true;
#endif
            auto* registry = cyhub_mcp_registry_configured(definitions.dump().c_str(), echo, release, configuration.dump().c_str());
            check(registry != nullptr, "Trace fixture registry failed");
            auto* session = cyhub_mcp_session(registry);
            check(session != nullptr, "Trace fixture session failed");
            cyhub_mcp_handle(session, R"({"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"trace-test","version":"1"}}})");
            auto call = [&](const std::string& name, const Json& args) {
                auto result = Json::parse(cyhub_mcp_handle(session, Json{{"jsonrpc", "2.0"}, {"id", 2}, {"method", "tools/call"},
                    {"params", {{"name", name}, {"arguments", args}}}}.dump().c_str()));
                check(!result.at("result").value("isError", false), "Trace fixture call failed");
            };
            call("cy_tools_search", {{"view", "documentation"}, {"query", "CYHUB_PRIVATE_QUERY"}});
            call("cy_tools_call", {{"name", "hub.private"}, {"arguments", {{"input", "CYHUB_PRIVATE_ARGUMENT"}}}});
#ifdef CYMCP_HAS_CODE_MODE
            call("cy_tools_execute", {{"code", "// CYHUB_PRIVATE_SCRIPT\nreturn await tools.call('hub.private',input);"},
                {"input", {{"value", "CYHUB_PRIVATE_INPUT"}}}});
#endif
            cyhub_mcp_session_destroy(session);
            cyhub_mcp_registry_destroy(registry);
        }
        cyhub_insight_stop(capture);
        Visitor visitor;
        cyi::TraceSummary summary;
        std::string error;
        check(cyi::ReadTrace(file.string(), visitor, summary, error, false), "Capture could not be read");
        check(summary.complete && summary.scope_errors == 0, "Capture is incomplete or has scope errors");
        check(visitor.sites.contains("CyEngineHub/MCP/Handle") && visitor.sites.contains("CyMCP.Core/Registry::invoke"),
            "Application and SDK do not share the trace runtime");
#ifdef CYMCP_HAS_CODE_MODE
        check(visitor.sites.contains("CyMCP.CodeMode/execute"), "Code Mode is missing from shared capture");
#endif
        std::ifstream stream(file, std::ios::binary);
        std::string bytes((std::istreambuf_iterator<char>(stream)), {});
        check(bytes.find("CYHUB_PRIVATE") == std::string::npos, "Capture leaks arguments, links, scripts or results");
        std::cout << "PASS shared application capture; no private payloads\n";
#else
        check(capture == nullptr, "Disabled build started a trace runtime");
        cyhub_insight_stop(nullptr);
        std::cout << "PASS tracing disabled without runtime\n";
#endif
        return 0;
    } catch (const std::exception& error) { std::cerr << error.what() << '\n'; return 1; }
}
