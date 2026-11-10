using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memora.Multiplayer
{
    public static class PlayerCharacters
    {
        private static readonly string[] ids = { "blue", "red", "green", "yellow", "purple", "orange" };
        private static readonly string[] names = { "Azul", "Vermelho", "Verde", "Amarelo", "Roxo", "Laranja" };
        private static readonly Color32[] colors = {
            new Color32(20, 111, 235, 255), new Color32(236, 55, 66, 255), new Color32(29, 170, 76, 255),
            new Color32(245, 188, 28, 255), new Color32(166, 61, 214, 255), new Color32(245, 132, 29, 255)
        };
        public static IReadOnlyList<string> Ids { get; } = Array.AsReadOnly(ids);
        public static int IndexOf(string id) => Array.IndexOf(ids, id);
        public static bool IsValid(string id) => IndexOf(id) >= 0;
        public static string Name(string id) => names[IndexOf(id)];
        public static Color Color(string id) => colors[IndexOf(id)];
    }
}
