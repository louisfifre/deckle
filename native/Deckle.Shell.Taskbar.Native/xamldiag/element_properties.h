#pragma once

namespace deckle::xamldiag
{
    std::wstring DescribeElement(winrt::Windows::Foundation::IInspectable const& element);

    std::wstring DescribeValue(winrt::Windows::Foundation::IInspectable const& value);
}
