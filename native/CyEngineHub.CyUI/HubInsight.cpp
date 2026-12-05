#include <cymcp/insight.hpp>
#if CYMCP_INSIGHT_ENABLED
#include <CyInsightLib/CyInsight.hpp>
#include <memory>
#endif
#if defined(_WIN32)
#define HUB_API extern "C" __declspec(dllexport)
#else
#define HUB_API extern "C" __attribute__((visibility("default")))
#endif

// The executable explicitly owns this handle, before creating producers and
// until all workers are joined. No DLL static, DllMain or per-library session.
HUB_API void* cyhub_insight_start(const char* file) {
#if CYMCP_INSIGHT_ENABLED
    try {
        auto session = std::make_unique<cyi::Session>();
        cyi::Config config;
        config.file = file; // CyInsightLib accepts UTF-8 directly on every platform.
        std::string error;
        if (!session->Start(config, error)) return nullptr;
        return session.release();
    } catch (...) { return nullptr; }
#else
    return nullptr;
#endif
}
HUB_API void cyhub_insight_stop(void* handle) {
#if CYMCP_INSIGHT_ENABLED
    delete static_cast<cyi::Session*>(handle);
#endif
}
