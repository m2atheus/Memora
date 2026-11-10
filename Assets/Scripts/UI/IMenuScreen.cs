using Memora.Core;

namespace Memora.UI
{
    public interface IMenuScreen
    {
        void Initialize(MenuSession session);
        void ShowError(string message);
    }
}
