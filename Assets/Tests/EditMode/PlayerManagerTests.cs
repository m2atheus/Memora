using System;
using System.Collections.Generic;
using Memora.Models;
using Memora.Multiplayer;
using NUnit.Framework;
using UnityEngine;

namespace Memora.Tests
{
    public sealed class PlayerManagerTests
    {
        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        [TestCase(6, true)]
        [TestCase(7, false)]
        public void EnforcesParticipantLimits(int count, bool expected)
        {
            var roster = new List<PlayerData>();
            for (int i = 0; i < count; i++)
                roster.Add(Player(i));
            Assert.That(PlayerManager.TryValidate(roster, out _), Is.EqualTo(expected));
        }

        [Test]
        public void RejectsDuplicateAndSeventhRegistration()
        {
            var manager = new PlayerManager();
            Assert.That(manager.TryRegister(null), Is.False);
            Assert.That(manager.CanStart, Is.False);
            Assert.That(manager.TryRegister(Player(0)), Is.True);
            Assert.That(manager.CanStart, Is.True, "A single participant is a valid solo match.");
            Assert.That(manager.TryRegister(Player(0)), Is.False);
            for (int i = 1; i < 6; i++)
                Assert.That(manager.TryRegister(Player(i)), Is.True);
            Assert.That(manager.CanStart, Is.True);
            Assert.That(manager.TryRegister(Player(6)), Is.False);
            Assert.That(manager.Players.Count, Is.EqualTo(6));
        }

        [Test]
        public void TurnsWrapAndNotifyOnlyWhenAValidRosterExists()
        {
            var manager = new PlayerManager();
            int events = 0;
            manager.TurnChanged += _ => events++;
            Assert.That(manager.TryAdvanceTurn(), Is.False);
            manager.Configure(new[] { Player(0), Player(1) });
            Assert.That(manager.TryAdvanceTurn(), Is.True);
            Assert.That(manager.CurrentPlayer.Id, Is.EqualTo("1"));
            manager.TryAdvanceTurn();
            Assert.That(manager.CurrentPlayer.Id, Is.EqualTo("0"));
            Assert.That(events, Is.EqualTo(3));
        }

        [Test]
        public void InvalidConfigurationPreservesExistingRoster()
        {
            var manager = new PlayerManager();
            manager.Configure(new[] { Player(0), Player(1) });
            Assert.Throws<ArgumentException>(() => manager.Configure(new PlayerData[0]));
            Assert.Throws<ArgumentException>(() => manager.Configure(new[] { Player(1), Player(2), Player(3), Player(4), Player(5), Player(6), Player(7) }));
            Assert.Throws<ArgumentException>(() => manager.Configure(new[] { Player(0), Player(0) }));
            Assert.That(manager.CurrentPlayer.Id, Is.EqualTo("0"));
            Assert.That(manager.Players.Count, Is.EqualTo(2));
        }

        private static PlayerData Player(int id) => new PlayerData(id.ToString(), $"Pessoa {id}", Color.white);
    }
}
