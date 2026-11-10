using System.Collections.Generic;
using Memora.Core;
using Memora.Events;
using Memora.Levels;
using Memora.Levels.Memory;
using Memora.Views;
using UnityEngine;

namespace Memora.Controllers
{
    /// <summary>Connects scene card slots to a runtime session and rejects input outside Playing.</summary>
    [DisallowMultipleComponent]
    public sealed class CardController : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private CardView[] cardViews = new CardView[0];
        [SerializeField, Min(0f)] private float mismatchDisplaySeconds = 1f;
        private readonly Dictionary<CardView, int> indices = new Dictionary<CardView, int>();
        private int boundVersion = -1;
        private float mismatchTimeRemaining;

        public MemorySession Session { get; private set; }

        private void OnEnable()
        {
            if (gameManager == null)
            {
                Debug.LogError("CardController requer uma referência a GameManager.", this);
                return;
            }
            gameManager.StateMachine.StateChanged += OnStateChanged;
            foreach (CardView view in cardViews)
            {
                if (view != null)
                    view.Clicked += OnCardClicked;
            }
            if (Session != null)
                Session.PairResolved += OnPairResolved;
            SynchronizeSession();
        }

        private void OnDisable()
        {
            if (gameManager != null)
                gameManager.StateMachine.StateChanged -= OnStateChanged;
            foreach (CardView view in cardViews)
            {
                if (view != null)
                    view.Clicked -= OnCardClicked;
            }
            if (Session != null)
                Session.PairResolved -= OnPairResolved;
        }

        private void OnStateChanged(GameState previous, GameState current) => SynchronizeSession();

        private void SynchronizeSession()
        {
            if (gameManager.StateMachine.CurrentState == GameState.MainMenu)
            {
                ClearSession();
                return;
            }
            if (boundVersion == gameManager.SessionVersion)
                return;
            ClearSession();
            LevelDefinition level = gameManager.Levels.CurrentLevel;
            if (level == null || level.Kind != LevelKind.Memory)
                return;

            if (cardViews.Length != level.Cards.Count)
            {
                Debug.LogError("CardController precisa de uma View para cada carta do nível, na mesma ordem.", this);
                return;
            }
            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] == null || indices.ContainsKey(cardViews[i]))
                {
                    indices.Clear();
                    Debug.LogError("As Views das cartas devem ser referências únicas e preenchidas.", this);
                    return;
                }
                indices.Add(cardViews[i], i);
            }

            Session = new MemorySession(level.Cards, new MatchValidator());
            Session.PairResolved += OnPairResolved;
            boundVersion = gameManager.SessionVersion;
            for (int i = 0; i < cardViews.Length; i++)
                cardViews[i].Bind(Session.Cards[i]);
        }

        private void ClearSession()
        {
            if (Session != null)
                Session.PairResolved -= OnPairResolved;
            Session = null;
            boundVersion = -1;
            mismatchTimeRemaining = 0f;
            indices.Clear();
            foreach (CardView view in cardViews)
            {
                if (view != null)
                    view.Bind(null);
            }
        }

        private void OnCardClicked(CardView view)
        {
            if (indices.TryGetValue(view, out int index))
                TrySelectCard(index);
        }

        public bool TrySelectCard(int index)
        {
            return isActiveAndEnabled && gameManager != null && gameManager.IsPlaying
                && Session != null && boundVersion == gameManager.SessionVersion
                && Session.TrySelect(index);
        }

        private void OnPairResolved(MatchResolvedEvent result)
        {
            if (result.IsMatch)
                gameManager.Scores.AddPoints(gameManager.Levels.CurrentLevel.PointsPerMatch);
            else
                mismatchTimeRemaining = mismatchDisplaySeconds;
        }

        private void Update()
        {
            if (gameManager == null || !gameManager.IsPlaying || Session == null || !Session.HasPendingMismatch)
                return;
            mismatchTimeRemaining -= Time.deltaTime;
            if (mismatchTimeRemaining <= 0f)
                Session.TryHideMismatch();
        }
    }
}
