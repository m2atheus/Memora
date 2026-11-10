using System.Collections.Generic;
using Memora.Levels;
using Memora.Models;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Memora.Tests
{
    public abstract class TestAssets
    {
        private readonly List<Object> objects = new List<Object>();

        protected T Track<T>(T value) where T : Object
        {
            objects.Add(value);
            return value;
        }

        protected CardData CreateCard(string id, string association)
        {
            var card = Track(ScriptableObject.CreateInstance<CardData>());
            var serialized = new SerializedObject(card);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("associationId").stringValue = association;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return card;
        }

        protected LevelDefinition CreateLevel(string id, LevelKind kind, params CardData[] cards)
        {
            var level = Track(ScriptableObject.CreateInstance<LevelDefinition>());
            var serialized = new SerializedObject(level);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = id;
            serialized.FindProperty("kind").enumValueIndex = (int)kind;
            SerializedProperty deck = serialized.FindProperty("cards");
            deck.arraySize = cards.Length;
            for (int i = 0; i < cards.Length; i++)
                deck.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return level;
        }

        [TearDown]
        public void DestroyTestObjects()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
            {
                if (objects[i] != null)
                    Object.DestroyImmediate(objects[i]);
            }
            objects.Clear();
        }
    }
}
