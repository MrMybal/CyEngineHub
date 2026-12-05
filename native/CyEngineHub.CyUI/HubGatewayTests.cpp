#include "HubGateway.hpp"
#include <atomic>
#include <fstream>
#include <future>
#include <iostream>

using namespace cymcp;
namespace {
void check(bool value, const char* message) {
    if (!value) throw std::runtime_error(message);
}
template<class F> void fails(F f) {
    try { f(); } catch (const Error&) { return; }
    throw std::runtime_error("Expected a rejected operation");
}
struct TempDocument {
    std::filesystem::path path = std::filesystem::temp_directory_path() / ("cyhub-doc-" + random_token(16) + ".md");
    TempDocument() { std::ofstream(path) << "guide body: private sentinel\n"; }
    ~TempDocument() { std::error_code ec; std::filesystem::remove(path, ec); }
};
void run(bool code_mode) {
    std::atomic_int calls{0};
    auto registry = std::make_shared<Registry>(Policy([](const auto& c, const auto& name, const auto&) {
        return c.principal == "owner" && name != "hub_denied" ? Decision::allow : Decision::deny;
    }));
    const Json schema = {{"type", "object"}, {"properties", {{"value", {{"type", "integer"}}}}},
                         {"required", {"value"}}, {"additionalProperties", false}};
    registry->add({"hub_double", "Double a number for chained calls", schema, schema, true,
        [&](const Json& args, const CallContext& context) {
            check(context.request_id == "contract" && context.transport_scope == "test", "Lost call context");
            ++calls;
            return Json{{"value", args.at("value").get<int>() * 2}};
        }});
    registry->add({"hub_write", "A mutation producing a multiline report", {{"type", "object"}, {"additionalProperties", false}},
        Json::object(), false, [&](const Json&, const CallContext&) {
            ++calls;
            return Json("before\nERROR first\nafter\nERROR second\ntail\nERROR third\n");
        }});
    registry->add({"hub_denied", "Restricted operation", {{"type", "object"}}, {{"type", "object"}}, false,
        [&](const auto&, const auto&) { ++calls; return Json::object(); }});
    registry->add({"op_inspect", "Inspect a repair workspace", {{"type", "object"}}, {{"type", "object"}}, true,
        [](const auto&, const auto&) { return Json::object(); }});
    TempDocument document;
    const auto utf8 = document.path.u8string();
    Json config = {{"codeMode", code_mode}, {"documentation", {{"enabled", true}, {"entries", Json::array({
        {{"id", "ai"}, {"title", "Agent guide"}, {"uri", "app://docs/ai"}, {"kind", "ai"}, {"format", "markdown"},
            {"resourcePath", std::string(utf8.begin(), utf8.end())}},
        {{"id", "manual"}, {"title", "Full CyDoc manual"}, {"uri", "file:///manual/Documentation.html#/fr/ai-mcp"}, {"format", "cydoc"}},
        {{"id", "pdf"}, {"title", "PDF manual"}, {"uri", "https://example.invalid/manual.pdf"}, {"format", "pdf"}}
    })}}}};
    cyhub::Gateway gateway(registry, config);
    CallContext context;
    context.principal = "owner";
    context.request_id = "contract";
    context.transport_scope = "test";
    auto call = [&](const std::string& name, const Json& args) { return gateway.tools->invoke(name, args, context); };
    check(gateway.tools->size() == (code_mode ? 6 : 5), "Bootstrap does not have five/six tools");
    const auto bootstrap = gateway.tools->describe().dump();
    check(bootstrap.find("app://docs/ai") == std::string::npos && bootstrap.find("hub.double") == std::string::npos,
          "Bootstrap leaks document links or application schemas");
    auto categories = call("cy_tools_search", {{"view", "categories"}});
    check(categories.at("total_functions") == 4 && categories.at("total_categories") == 2, "Category totals differ");
    auto selected = call("cy_tools_search", {{"category", "hub"}, {"query", "chained"}});
    check(selected.at("tools").size() == 1 && calls == 0, "Category/search executes or loses descriptions");
    check(call("cy_tools_describe", {{"name", "hub.double"}}).at("inputSchema") == schema, "Input schema changed");
    check(call("cy_tools_call", {{"name", "hub.double"}, {"arguments", {{"value", 3}}}}).at("value") == 6, "Simple call failed");
    int before = calls;
    fails([&] { call("cy_tools_call", {{"name", "hub.double"}, {"arguments", {{"value", "bad"}}}}); });
    fails([&] { call("cy_tools_call", {{"name", "hub.denied"}, {"arguments", Json::object()}}); });
    check(calls == before, "Schema or policy failure invoked host");
    const Json grep = {{"text", "error"}, {"ignore_case", true}, {"limit", 1}, {"context_lines", 1}};
    auto page = call("cy_tools_call", {{"name", "hub.write"}, {"arguments", Json::object()}, {"grep", grep}});
    check(calls == before + 1 && page.at("matches").size() == 1, "Grep must invoke mutation exactly once");
    check(page["matches"][0]["before"].size() == 1 && page["matches"][0]["after"].size() == 1, "Grep context absent");
    const auto uri = page.at("resource").at("uri");
    int matches = 1;
    while (page.contains("nextCursor")) {
        auto query = grep;
        query["uri"] = uri;
        query["cursor"] = page["nextCursor"];
        page = call("cy_resources_grep", query);
        matches += static_cast<int>(page.at("matches").size());
    }
    check(matches == 3 && calls == before + 1, "Pagination replayed a mutation or lost lines");
    CallContext other = context;
    other.principal = "other";
    fails([&] { gateway.tools->invoke("cy_resources_read", {{"uri", uri}}, other); });
    cyhub::Gateway isolated(registry, config);
    fails([&] { isolated.tools->invoke("cy_resources_read", {{"uri", uri}}, context); });
    auto invalid_grep = grep;
    invalid_grep["limit"] = 0;
    fails([&] { call("cy_tools_call", {{"name", "hub.write"}, {"arguments", Json::object()}, {"grep", invalid_grep}}); });
    check(calls == before + 1, "Invalid grep ran a mutation");
    auto docs = call("cy_tools_search", {{"view", "documentation"}, {"kind", "ai"}});
    check(docs.at("total_documents") == 1 && docs["documentation"][0]["readable"] == true, "AI guide not readable");
    // Rewrite after index discovery: a lazy first read must see this equal-size snapshot.
    std::ofstream(document.path) << "guide body: changed sentinel\n";
    check(call("cy_resources_read", {{"uri", "app://docs/ai"}}).dump().find("changed sentinel") != std::string::npos,
          "Documentation was read before the explicit resource call");
    docs = call("cy_tools_search", {{"view", "documentation"}, {"query", "cydoc"}});
    check(docs["documentation"][0]["readable"] == false, "CyDoc link implies automatic fetching");
    CallContext stopped = context;
    stopped.cancellation = Cancellation{};
    stopped.cancellation.cancel();
    fails([&] { gateway.tools->invoke("cy_tools_call", {{"name", "hub.write"}, {"arguments", Json::object()}}, stopped); });
    if (code_mode) {
        auto result = call("cy_tools_execute", {{"code", "const a = await tools.call('hub.double', {value: input}); const b = await tools.call('hub.double', a); return b.value;"}, {"input", 5}});
        check(result.at("result") == 20 && result.at("calls") == 2, "Chained APIs failed");
        result = call("cy_tools_execute", {{"code", "return (await tools.call('hub.write', {}, {grep:{text:'ERROR',limit:1,context_lines:1}})).matches.length;"}});
        check(result.at("result") == 1, "Native grep from Code Mode failed");
        fails([&] { call("cy_tools_execute", {{"code", "await tools.call('hub.denied', {});"}}); });
        before = calls;
        fails([&] { call("cy_tools_execute", {{"code", "await tools.call('hub.write', {}); throw new Error('stop');"}}); });
        check(calls == before + 1, "Failed script replayed a completed mutation");
        check(call("cy_tools_execute", {{"code", "return [typeof require,typeof process,typeof fetch];"}}).at("result") ==
              Json::array({"undefined", "undefined", "undefined"}), "Script exposes host runtime");
        CallContext running = context;
        running.cancellation = Cancellation{};
        auto waiting = std::async(std::launch::async, [&] {
            fails([&] { gateway.tools->invoke("cy_tools_execute", {{"code", "while(true) {}"}}, running); });
        });
        std::this_thread::sleep_for(std::chrono::milliseconds(30));
        running.cancellation.cancel();
        waiting.get();
    }
    std::cout << "PASS gateway: discovery, categories, policy/schema, paginated grep, documentation, isolation; Code Mode=" << code_mode << '\n';
}
}
int main() {
    try {
        auto many = std::make_shared<Registry>(Policy::allow_all());
        for (int i = 0; i < 25; ++i)
            many->add({"group" + std::to_string(i) + ".inspect", "Searchable inspection", {{"type", "object"}},
                {{"type", "object"}}, true, [](const auto&, const auto&) { return Json::object(); }});
        cyhub::Gateway paged(many);
        auto first = paged.tools->invoke("cy_tools_search", {{"view", "categories"}});
        auto second = paged.tools->invoke("cy_tools_search", {{"view", "categories"}, {"cursor", first.at("nextCursor")}});
        check(first.at("total_functions") == 25 && first.at("categories").size() == 20 &&
              second.at("categories").size() == 5, "Categories are not paginated");
        run(false);
#ifdef CYMCP_HAS_CODE_MODE
        run(true);
#else
        auto registry = std::make_shared<Registry>(Policy::allow_all());
        fails([&] { cyhub::Gateway gateway(registry, {{"codeMode", true}}); });
#endif
        return 0;
    } catch (const std::exception& error) { std::cerr << error.what() << '\n'; return 1; }
}
