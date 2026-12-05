#pragma once
#include <cymcp/resources.hpp>

namespace cyhub {
// Own one of these per connection. Resources are never shared across transports.
struct Gateway {
    std::shared_ptr<const cymcp::Registry> tools;
    std::shared_ptr<cymcp::ResourceRegistry> resources;
    Gateway(std::shared_ptr<const cymcp::Registry> operations,
            const cymcp::Json& configuration = cymcp::Json::object());
};
std::string categorized_name(const std::string& name);
}
