using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DynAgentGameplay
{
    [DisallowMultipleComponent]
    public sealed class RpgGameplayPanel : MonoBehaviour
    {
        [Header("Backend")]
        [SerializeField] private string serverUrl = "http://127.0.0.1:8000";
        [Tooltip("Optional override. If empty, use the existing LocationSync component.")]
        [SerializeField] private string locationId = "";

        [Header("Player")]
        [Tooltip("Optional movement component. PlayerController is detected automatically.")]
        [SerializeField] private Behaviour movement;
        [Tooltip("Optional player position for distance checks. Defaults to this transform.")]
        [SerializeField] private Transform playerInteractionPoint;
        [Tooltip("Optional old dialogue Canvas, if kept for other NPCs. Hide new prompts while it is open.")]
        [SerializeField] private GameObject legacyDialogueCanvas;
        [SerializeField] private KeyCode interactKey = KeyCode.F;
        [SerializeField] private KeyCode socialKey = KeyCode.E;

        private static RpgGameplayPanel owner;
        private RpgWorldTarget nearby, active;
        private bool opened, busy, locationReady, oldCursorVisible, wasMovementEnabled, wasPlayerAllowed;
        private Behaviour lockedMovement;
        private PlayerController lockedPlayer;
        private CursorLockMode oldCursorLock;
        private Catalog catalog;
        private GameState state;
        private bool hasObservedPlayerHealth;
        private int lastObservedPlayerHealth;
        private string pendingItem, pendingId;
        private string status = "", draft = "";
        private int tab;
        private Vector2 conversationScroll, itemScroll;

        [Header("Inventory")]
        [SerializeField] private KeyCode inventoryKey = KeyCode.I;
        private bool inventoryOpen;
        private InventoryData inventoryData;
        private Vector2 inventoryScroll;
        private string pendingUseItem, pendingUseId;
        private CursorLockMode inventoryOldCursorLock;
        private bool inventoryOldCursorVisible, inventoryWasMovementEnabled, inventoryWasPlayerAllowed;
        private Behaviour inventoryLockedMovement;
        private PlayerController inventoryLockedPlayer;
        private bool scrollToEnd;
        private readonly Dictionary<string, List<string>> transcripts =
            new Dictionary<string, List<string>>();
        private const string InputControl = "DynAgentFreeText";

        [Serializable] private class TextRequest { public string text, target; }
        [Serializable] private class LocationRequest { public string location; }
        [Serializable] private class BuyRequest { public string item_id, request_id; }
        [Serializable] private class UseItemRequest { public string item_id, request_id; }
        [Serializable] private class InventoryItem
        {
            public string id, name, description;
            public int quantity;
            public bool usable;
        }
        [Serializable] private class InventoryData
        {
            public InventoryItem[] items;
            public int player_health, max_health;
        }
        [Serializable] private class UseReceipt
        {
            public string item_id, request_id;
            public int health_before, health_after, healed;
            public bool replayed;
        }
        [Serializable] private class UseItemResponse
        {
            public bool success;
            public string message;
            public UseReceipt receipt;
            public InventoryData inventory;
        }
        [Serializable] private class GameState
        {
            public int player_health, enemy_health, gold, bartender_health;
            public bool bartender_hostile;
        }
        [Serializable] private class StateResponse { public GameState state; }
        [Serializable] private class Turn { public bool success; public string response; public GameState state; }
        [Serializable] private class Item
        {
            public string id, name;
            public int base_price, price, stock;
        }
        [Serializable] private class Catalog
        {
            public Item[] items;
            public int gold, discount;
            public bool available;
        }
        [Serializable] private class Receipt { public int price; }
        [Serializable] private class PurchaseResponse { public Catalog catalog; public Receipt receipt; }
        [Serializable] private class ErrorResponse { public string detail; }
        private class Reply { public bool ok; public long code; public string body, error; }
        private sealed class Service
        {
            public readonly string Name, Command;
            public readonly int Price;
            public Service(string name, int price, string command)
            { Name = name; Price = price; Command = command; }
        }
        // Same menu and commands as the existing TavernMenuUI/BartenderMenuUI
        // and TavernAgent. Python still calculates and commits every order.
        private static readonly Service[] TavernServices =
        {
            new Service("Water", 1, "I would like to order water."),
            new Service("Ale", 2, "I would like to order an ale."),
            new Service("Beer", 3, "I would like to order a beer."),
            new Service("Mead", 5, "I would like to order mead."),
            new Service("Wine", 6, "I would like to order wine."),
            new Service("Finest drink", 12, "I would like to order the finest drink."),
            new Service("Royal wine", 20, "I would like to order royal wine."),
            new Service("Hot meal", 5, "I would like to order a meal."),
            new Service("Rent a room", 10, "I would like to rent a room.")
        };

        private Vector3 PlayerPosition => playerInteractionPoint != null
            ? playerInteractionPoint.position : transform.position;
        private bool LegacyOpen => legacyDialogueCanvas != null && legacyDialogueCanvas.activeInHierarchy;
        private KeyCode KeyFor(RpgWorldTarget target) => target.kind == RpgWorldTarget.TargetKind.Enemy
            ? interactKey : socialKey;

        private void OnEnable()
        {
            if (owner != null && owner != this)
            {
                Debug.LogWarning("Only one RpgGameplayPanel may be active. Remove the duplicate from " + name);
                enabled = false;
                return;
            }
            owner = this;
        }

        private bool InRange(RpgWorldTarget target)
        {
            return target != null && target.transform != transform && !target.transform.IsChildOf(transform) &&
                target.IsInRange(PlayerPosition);
        }

        private RpgWorldTarget FindNearest()
        {
            RpgWorldTarget result = null;
            float best = float.PositiveInfinity;
            foreach (var target in RpgWorldTarget.EnabledTargets)
            {
                if (!InRange(target)) continue;
                float distance = (target.InteractionPosition - PlayerPosition).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    result = target;
                }
            }
            return result;
        }

        private void Update()
        {
            if (opened)
            {
                // Use the active target, not a lingering reference from a previous scan.
                if (!InRange(active) || Input.GetKeyDown(KeyCode.Escape))
                    Close();
                return;
            }

            if (inventoryOpen)
            {
                if (Input.GetKeyDown(inventoryKey) || Input.GetKeyDown(KeyCode.Escape))
                    CloseInventory();
                return;
            }

            if (!busy && !LegacyOpen && Input.GetKeyDown(inventoryKey))
            {
                OpenInventory();
                return;
            }

            // Re-evaluate the exact radius each frame. No stale prompt after walking away.
            nearby = busy || LegacyOpen ? null : FindNearest();
            if (nearby != null && Input.GetKeyDown(KeyFor(nearby)))
                Open(nearby);
        }

        private void OpenInventory()
        {
            if (opened || inventoryOpen || busy || LegacyOpen) return;
            inventoryOpen = true;
            inventoryData = null;
            inventoryScroll = Vector2.zero;
            status = "";

            inventoryOldCursorVisible = Cursor.visible;
            inventoryOldCursorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            inventoryLockedMovement = movement != null ? movement : GetComponent<PlayerController>();
            inventoryLockedPlayer = inventoryLockedMovement as PlayerController;
            if (inventoryLockedPlayer != null)
            {
                inventoryWasPlayerAllowed = inventoryLockedPlayer.canMove;
                inventoryLockedPlayer.canMove = false;
            }
            else if (inventoryLockedMovement != null && inventoryLockedMovement != this)
            {
                inventoryWasMovementEnabled = inventoryLockedMovement.enabled;
                inventoryLockedMovement.enabled = false;
            }

            StartInventoryAction(LoadInventory());
        }

        private void CloseInventory()
        {
            if (!inventoryOpen) return;
            inventoryOpen = false;
            Cursor.lockState = inventoryOldCursorLock;
            Cursor.visible = inventoryOldCursorVisible;
            if (inventoryLockedPlayer != null)
                inventoryLockedPlayer.canMove = inventoryWasPlayerAllowed;
            else if (inventoryLockedMovement != null && inventoryLockedMovement != this)
                inventoryLockedMovement.enabled = inventoryWasMovementEnabled;
            inventoryLockedPlayer = null;
            inventoryLockedMovement = null;
        }

        private void StartInventoryAction(IEnumerator operation)
        {
            if (busy || !inventoryOpen) return;
            busy = true;
            StartCoroutine(Run(operation));
        }

        private void Open(RpgWorldTarget target)
        {
            if (busy || LegacyOpen || !InRange(target)) return;
            active = target;
            nearby = null;
            opened = true;
            state = null;
            catalog = null;
            locationReady = false;
            status = "";
            draft = "";
            tab = 0;
            conversationScroll = Vector2.zero;
            itemScroll = Vector2.zero;
            scrollToEnd = true;

            oldCursorVisible = Cursor.visible;
            oldCursorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Prefer canMove to keep CharacterController gravity running.
            lockedMovement = movement != null ? movement : GetComponent<PlayerController>();
            lockedPlayer = lockedMovement as PlayerController;
            if (lockedPlayer != null)
            {
                wasPlayerAllowed = lockedPlayer.canMove;
                lockedPlayer.canMove = false;
            }
            else if (lockedMovement != null && lockedMovement != this)
            {
                wasMovementEnabled = lockedMovement.enabled;
                lockedMovement.enabled = false;
            }

            StartAction(Refresh(target.kind), false);
        }

        private void Close()
        {
            if (!opened) return;
            opened = false;
            active = null;
            nearby = null;
            Cursor.lockState = oldCursorLock;
            Cursor.visible = oldCursorVisible;
            if (lockedPlayer != null)
                lockedPlayer.canMove = wasPlayerAllowed;
            else if (lockedMovement != null && lockedMovement != this)
                lockedMovement.enabled = wasMovementEnabled;
            lockedPlayer = null;
            lockedMovement = null;
        }

        private void OnDisable()
        {
            Close();
            CloseInventory();
            StopAllCoroutines();
            busy = false;
            nearby = null;
            if (owner == this) owner = null;
        }

        private bool CanAct => opened && InRange(active) && !busy && locationReady;
        private bool IsShop => active != null && active.kind == RpgWorldTarget.TargetKind.Merchant;
        private bool IsTavern => active != null && active.kind == RpgWorldTarget.TargetKind.Bartender;

        private void StartAction(IEnumerator operation, bool requireReady = true)
        {
            if (busy || !opened || !InRange(active) || (requireReady && !locationReady)) return;
            busy = true;
            StartCoroutine(Run(operation));
        }

        private IEnumerator Run(IEnumerator operation)
        {
            try { yield return operation; }
            finally { busy = false; }
        }

        private IEnumerator EnsureLocation()
        {
            locationReady = false;
            if (!string.IsNullOrWhiteSpace(locationId))
            {
                var response = new Reply();
                yield return Send("/location", JsonUtility.ToJson(
                    new LocationRequest { location = locationId.Trim() }), response);
                locationReady = response.ok;
                if (!locationReady) status = response.error;
                yield break;
            }
            LocationSync sync = FindObjectOfType<LocationSync>();
            if (sync != null)
            {
                yield return sync.EnsureCurrentLocation(ok => locationReady = ok);
                if (!locationReady) status = "Could not synchronize the location. Refresh to retry.";
            }
            else
                locationReady = true; // Use the current server location as before.
        }

        private IEnumerator Refresh(RpgWorldTarget.TargetKind kind)
        {
            status = "";
            yield return EnsureLocation();
            if (!locationReady) yield break;
            if (kind == RpgWorldTarget.TargetKind.Merchant) yield return LoadCatalog();
            else yield return LoadState();
        }

        private IEnumerator LoadState()
        {
            var response = new Reply();
            yield return Send("/state", null, response);
            state = response.ok ? Read<StateResponse>(response.body)?.state : null;
            if (state == null) status = response.ok ? "Invalid state response." : response.error;
            else ObservePlayerHealth(state.player_health);
        }

        private IEnumerator LoadCatalog()
        {
            var response = new Reply();
            yield return Send("/shop/catalog", null, response);
            catalog = response.ok ? Read<Catalog>(response.body) : null;
            if (catalog == null || catalog.items == null)
            {
                catalog = null;
                status = response.ok ? "Invalid shop response." : response.error;
            }
        }

        private void Append(string npc, string line)
        {
            if (!transcripts.TryGetValue(npc, out var lines))
            {
                lines = new List<string>();
                transcripts.Add(npc, lines);
            }
            lines.Add(line);
            if (lines.Count > 80) lines.RemoveAt(0);
            scrollToEnd = true;
        }

        private void Submit(string text)
        {
            text = (text ?? "").Trim();
            if (!CanAct || text.Length == 0) return;
            var target = active;
            StartAction(Interact(text, target.BackendTarget, target.DisplayName, target.kind));
        }

        private IEnumerator Interact(string text, string target, string title, RpgWorldTarget.TargetKind kind)
        {
            status = "";
            yield return EnsureLocation();
            if (!locationReady || !opened || !InRange(active)) yield break;
            if (kind != RpgWorldTarget.TargetKind.Enemy)
                Append(target, "You: " + text);

            var reply = new Reply();
            yield return Send("/interact", JsonUtility.ToJson(new TextRequest
            {
                text = text, target = target
            }), reply);
            Turn turn = reply.ok ? Read<Turn>(reply.body) : null;
            if (turn == null || !turn.success)
            {
                status = reply.ok
                    ? (turn != null && !string.IsNullOrEmpty(turn.response) ? turn.response : "Invalid interaction response.")
                    : reply.error;
                if (kind != RpgWorldTarget.TargetKind.Enemy)
                    Append(target, "System: " + status);
                // The server might have committed before the connection failed.
                if (!reply.ok) status += " Refresh before repeating an action.";
                if (kind == RpgWorldTarget.TargetKind.Merchant) catalog = null;
                else state = null;
                yield break;
            }

            state = turn.state;
            if (state != null) ObservePlayerHealth(state.player_health);
            string result = turn.response ?? "";
            status = result;
            if (kind != RpgWorldTarget.TargetKind.Enemy)
                Append(target, title + ": " + result);

            // A free-text conversation can change prices, availability and gold.
            if (kind == RpgWorldTarget.TargetKind.Merchant) yield return LoadCatalog();
            else if (state == null) yield return LoadState();
        }

        private IEnumerator Buy(string item)
        {
            status = "";
            yield return EnsureLocation();
            if (!locationReady || !opened || !InRange(active)) yield break;
            if (pendingId == null)
            {
                pendingItem = item;
                pendingId = Guid.NewGuid().ToString();
            }

            var response = new Reply();
            yield return Send("/shop/buy", JsonUtility.ToJson(new BuyRequest
            {
                item_id = pendingItem, request_id = pendingId
            }), response);
            var purchase = response.ok ? Read<PurchaseResponse>(response.body) : null;
            if (purchase != null && purchase.catalog != null && purchase.catalog.items != null)
            {
                string itemName = pendingItem;
                foreach (var candidate in purchase.catalog.items)
                    if (candidate.id == pendingItem) itemName = candidate.name;
                catalog = purchase.catalog;
                status = "Purchased " + itemName +
                    (purchase.receipt != null ? " for " + purchase.receipt.price + " gold." : ".");
                Append("merchant", "System: " + status);
                pendingId = pendingItem = null;
            }
            else
            {
                status = response.ok ? "Unknown purchase result." : response.error;
                catalog = null;
                if (response.code >= 400 && response.code < 500)
                    pendingId = pendingItem = null;
                else
                    status += " Retry the pending purchase to confirm.";
                Append("merchant", "System: " + status);
                yield return LoadCatalog();
            }
        }

        private IEnumerator LoadInventory()
        {
            var response = new Reply();
            yield return Send("/inventory", null, response);
            var payload = response.ok ? Read<InventoryData>(response.body) : null;
            if (payload != null) ObservePlayerHealth(payload.player_health);
            if (payload == null || payload.items == null)
            {
                inventoryData = null;
                status = response.ok ? "Invalid inventory response." : response.error;
                yield break;
            }
            inventoryData = payload;
            status = "";
        }

        private IEnumerator UseInventoryItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) yield break;
            if (pendingUseId == null)
            {
                pendingUseItem = itemId;
                pendingUseId = Guid.NewGuid().ToString();
            }

            var response = new Reply();
            yield return Send("/inventory/use", JsonUtility.ToJson(new UseItemRequest
            {
                item_id = pendingUseItem,
                request_id = pendingUseId
            }), response);

            var result = response.ok ? Read<UseItemResponse>(response.body) : null;
            if (result != null && result.success && result.inventory != null && result.inventory.items != null)
            {
                inventoryData = result.inventory;
                ObservePlayerHealth(inventoryData.player_health);
                if (result.receipt != null)
                {
                    status = result.message + " Health: " + result.receipt.health_before +
                        " → " + result.receipt.health_after + ".";
                }
                else status = result.message ?? "Item used.";
                pendingUseItem = pendingUseId = null;
            }
            else
            {
                status = response.ok
                    ? (result != null && !string.IsNullOrEmpty(result.message) ? result.message : "Unknown item-use result.")
                    : response.error;
                if (response.code >= 400 && response.code < 500)
                    pendingUseItem = pendingUseId = null;
                else
                    status += " Retry the pending use to confirm.";
                // Refresh the visible inventory, but preserve the same request ID on uncertain outcomes.
                string useStatus = status;
                yield return LoadInventory();
                if (!string.IsNullOrEmpty(useStatus)) status = useStatus;
            }
        }

        // A snapshot establishes a baseline; only a later decrease is a hit.
        private void ObservePlayerHealth(int health)
        {
            if (hasObservedPlayerHealth && health < lastObservedPlayerHealth)
            {
                var animationDriver = GetComponent<PlayerAnimationDriver>();
                if (animationDriver == null && movement != null)
                    animationDriver = movement.GetComponent<PlayerAnimationDriver>();
                if (animationDriver != null) animationDriver.PlayHit();
            }
            lastObservedPlayerHealth = health;
            hasObservedPlayerHealth = true;
        }

        private static T Read<T>(string text) where T : class
        {
            try { return JsonUtility.FromJson<T>(text); }
            catch (Exception ex) { Debug.LogWarning("Gameplay response: " + ex.Message); return null; }
        }

        private IEnumerator Send(string path, string json, Reply reply)
        {
            using (var request = new UnityWebRequest(serverUrl.TrimEnd('/') + path,
                       json == null ? "GET" : "POST"))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = json == null ? 15 : 180;
                if (json != null)
                {
                    request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                    request.SetRequestHeader("Content-Type", "application/json");
                }
                yield return request.SendWebRequest();
                reply.code = request.responseCode;
                reply.body = request.downloadHandler.text;
                reply.ok = request.result == UnityWebRequest.Result.Success;
                if (!reply.ok)
                {
                    string detail = string.IsNullOrEmpty(reply.body) ? null : Read<ErrorResponse>(reply.body)?.detail;
                    reply.error = string.IsNullOrEmpty(detail)
                        ? "Server request failed (" + reply.code + "): " + request.error : detail;
                }
            }
        }

        private void OnGUI()
        {
            if (owner != this) return;
            if (inventoryOpen)
            {
                DrawInventory();
                return;
            }
            if (!opened)
            {
                if (!busy && !LegacyOpen && InRange(nearby))
                    GUI.Box(new Rect(12, Screen.height - 44, Mathf.Min(300, Screen.width - 24), 32),
                        KeyFor(nearby) + "  -  " + nearby.DisplayName);
                if (!busy && !LegacyOpen)
                    GUI.Box(new Rect(Screen.width - 164, Screen.height - 44, 152, 32), inventoryKey + "  -  Inventory");
                return;
            }
            if (!InRange(active)) return;

            bool oldEnabled = GUI.enabled;
            bool social = active.kind != RpgWorldTarget.TargetKind.Enemy;
            float w = Mathf.Min(social ? 580 : 460, Screen.width - 24);
            float h = Mathf.Min(social ? 520 : 420, Screen.height - 24);
            var wrap = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };

            GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h),
                GUI.skin.window);
            GUILayout.Label(active.DisplayName);
            if (social) DrawSocial(wrap);
            else DrawCombat(wrap);

            GUI.enabled = oldEnabled;
            if (busy) GUILayout.Label("Waiting for server...");
            if (GUILayout.Button("Close  (Esc)")) Close();
            GUILayout.EndArea();
            GUI.enabled = oldEnabled;
        }

        private void DrawInventory()
        {
            bool oldEnabled = GUI.enabled;
            float w = Mathf.Min(520, Screen.width - 24);
            float h = Mathf.Min(460, Screen.height - 24);
            var wrap = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
            GUILayout.BeginArea(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), GUI.skin.window);
            GUILayout.Label("Inventory");
            if (inventoryData != null)
            {
                GUILayout.Label("Health: " + inventoryData.player_health + " / " + inventoryData.max_health);
                inventoryScroll = GUILayout.BeginScrollView(inventoryScroll);
                if (inventoryData.items.Length == 0)
                    GUILayout.Label("Your inventory is empty.");
                foreach (var item in inventoryData.items)
                {
                    if (item == null) continue;
                    GUILayout.BeginHorizontal();
                    GUILayout.BeginVertical();
                    GUILayout.Label(item.name + "  × " + item.quantity);
                    if (!string.IsNullOrEmpty(item.description)) GUILayout.Label(item.description, wrap);
                    GUILayout.EndVertical();
                    GUI.enabled = !busy && item.usable && item.quantity > 0 &&
                        inventoryData.player_health < inventoryData.max_health;
                    if (GUILayout.Button("Use", GUILayout.Width(72)))
                        StartInventoryAction(UseInventoryItem(item.id));
                    GUI.enabled = !busy;
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
            }
            else if (busy) GUILayout.Label("Loading inventory...");
            else GUILayout.Label("Inventory unavailable.");

            if (pendingUseId != null)
            {
                GUI.enabled = !busy;
                if (GUILayout.Button("Retry pending use"))
                    StartInventoryAction(UseInventoryItem(pendingUseItem));
            }
            GUI.enabled = oldEnabled;
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, wrap);
            if (GUILayout.Button("Close  (I / Esc)")) CloseInventory();
            GUILayout.EndArea();
            GUI.enabled = oldEnabled;
        }

        private void DrawCombat(GUIStyle wrap)
        {
            if (state != null)
                GUILayout.Label("Player HP: " + state.player_health + "   Enemy HP: " + state.enemy_health);
            bool ended = state != null && (state.enemy_health <= 0 || state.player_health <= 0);
            GUI.enabled = CanAct && state != null && !ended;
            if (GUILayout.Button("Attack"))
            {
                var animationDriver = GetComponent<PlayerAnimationDriver>();
                if (animationDriver == null && movement != null)
                    animationDriver = movement.GetComponent<PlayerAnimationDriver>();
                if (animationDriver != null) animationDriver.PlayAttack();
                Submit("Attack the enemy");
            }
            GUI.enabled = !busy;
            if (GUILayout.Button("Refresh status")) StartAction(Refresh(active.kind), false);
            GUI.enabled = true;
            if (ended) GUILayout.Label(state.enemy_health <= 0 ? "Enemy defeated." : "Player defeated.");
            itemScroll = GUILayout.BeginScrollView(itemScroll);
            if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, wrap);
            GUILayout.EndScrollView();
        }

        private void DrawSocial(GUIStyle wrap)
        {
            if (IsShop && catalog != null)
                GUILayout.Label("Gold: " + catalog.gold + "   Discount: " + catalog.discount + "%");
            else if (state != null)
                GUILayout.Label("Gold: " + state.gold);
            else GUILayout.Label("Gold: --");

            int previous = tab;
            tab = GUILayout.Toolbar(tab, new[] { "Talk", IsShop ? "Shop" : "Drinks & services" });
            if (previous != tab && tab == 0) scrollToEnd = true;

            if (tab == 0)
            {
                if (scrollToEnd) conversationScroll.y = 1000000f;
                conversationScroll = GUILayout.BeginScrollView(conversationScroll);
                if (transcripts.TryGetValue(active.BackendTarget, out var lines))
                    foreach (var line in lines) GUILayout.Label(line, wrap);
                else GUILayout.Label("Start a conversation.", wrap);
                GUILayout.EndScrollView();
                if (Event.current.type == EventType.Repaint) scrollToEnd = false;
            }
            else
            {
                itemScroll = GUILayout.BeginScrollView(itemScroll);
                if (IsShop) DrawShop();
                else DrawTavern();
                GUI.enabled = true;
                if (!string.IsNullOrEmpty(status)) GUILayout.Label(status, wrap);
                GUILayout.EndScrollView();
            }

            if (tab == 0 && !busy && (!locationReady || (IsShop ? catalog == null : state == null)) && !string.IsNullOrEmpty(status))
                GUILayout.Label(status, wrap);
            GUI.enabled = !busy;
            if (GUILayout.Button("Refresh status")) StartAction(Refresh(active.kind), false);
            GUI.enabled = CanAct;
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(InputControl);
            draft = GUILayout.TextField(draft ?? "", 1000, GUILayout.ExpandWidth(true));
            bool enter = GUI.GetNameOfFocusedControl() == InputControl &&
                Event.current.type == EventType.KeyDown &&
                (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            GUI.enabled = CanAct && !string.IsNullOrWhiteSpace(draft);
            bool send = GUILayout.Button("Send", GUILayout.Width(72));
            if ((send || enter) && CanAct && !string.IsNullOrWhiteSpace(draft))
            {
                if (enter) Event.current.Use();
                tab = 0;
                Submit(draft);
                draft = "";
            }
            GUILayout.EndHorizontal();
            GUI.enabled = true;
        }

        private void DrawShop()
        {
            if (catalog != null)
            {
                if (!catalog.available) GUILayout.Label("Merchant unavailable.");
                foreach (var item in catalog.items)
                {
                    if (item == null) continue;
                    GUI.enabled = CanAct && pendingId == null && catalog.available &&
                        item.stock > 0 && catalog.gold >= item.price;
                    if (GUILayout.Button(item.name + "  |  " + item.price + " gold  |  stock " + item.stock))
                        StartAction(Buy(item.id));
                }
            }
            if (pendingId != null)
            {
                GUI.enabled = CanAct;
                if (GUILayout.Button("Retry pending purchase"))
                    StartAction(Buy(pendingItem));
            }
            GUI.enabled = CanAct && pendingId == null && catalog != null && catalog.available;
            if (GUILayout.Button("Ask for discount"))
                Submit("Ask the merchant for a discount");
            GUI.enabled = true;
        }

        private void DrawTavern()
        {
            bool available = state != null && state.player_health > 0 &&
                state.bartender_health > 0 && !state.bartender_hostile;
            if (state != null && !available) GUILayout.Label("Bartender unavailable.");
            foreach (var service in TavernServices)
            {
                GUI.enabled = CanAct && available && state.gold >= service.Price;
                if (GUILayout.Button(service.Name + "  |  " + service.Price + " gold"))
                    Submit(service.Command);
            }
            GUI.enabled = true;
        }
    }
}
