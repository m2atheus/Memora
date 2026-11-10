using Memora.Models;

namespace Memora.Levels.Memory
{
    public interface IMatchValidator
    {
        bool IsMatch(CardData first, CardData second);
    }
}
