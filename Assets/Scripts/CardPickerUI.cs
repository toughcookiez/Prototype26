using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Card selection screen for the losing player. Watches MatchManager.CurrentOffer and builds a uGUI canvas on the fly.
/// Cards slide in one after another, lift and grow on hover, and can be picked by clicking or pressing 1-5.
public class CardPickerUI : MonoBehaviour
{
    const float CardW = 270f, CardH = 390f, HeaderH = 120f, Spacing = 26f;

    static readonly Color Panel = new Color(0.12f, 0.13f, 0.17f);
    static readonly Color Dim = new Color(0.03f, 0.04f, 0.06f, 0.5f);

    GameObject root;
    CanvasGroup backdrop;
    int[] shownOffer;
    float age;
    readonly List<CardButton> cards = new List<CardButton>();
    Font font;
    bool choosing;       // a card was picked, the pick animation is playing
    float chooseTimer;

    void Update()
    {
        var mm = MatchManager.Instance;
        var offer = mm != null ? mm.CurrentOffer : null;

        if (!ReferenceEquals(offer, shownOffer))
        {
            Teardown();
            shownOffer = offer;
            if (offer != null && offer.Length > 0) Build(offer);
        }

        if (root == null) return;
        age += Time.unscaledDeltaTime;
        backdrop.alpha = Mathf.Clamp01(age / 0.25f);

        // After a pick: let the animation play out, fade the screen, then close it
        if (choosing)
        {
            chooseTimer += Time.unscaledDeltaTime;
            backdrop.alpha *= 1f - Mathf.Clamp01((chooseTimer - 0.6f) / 0.3f);
            if (chooseTimer >= 0.9f && mm != null) { mm.CurrentOffer = null; choosing = false; }
            return;
        }

        // Number-key shortcuts
        var kb = Keyboard.current;
        if (kb != null)
            for (int i = 0; i < cards.Count && i < 9; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { cards[i].Click(); break; }
    }

    void OnDestroy() => Teardown();

    void Teardown()
    {
        RetroStyle.SetUiMode(this, false);
        if (root != null) Destroy(root);
        root = null;
        cards.Clear();
        age = 0f;
        choosing = false;
        chooseTimer = 0f;
    }

    // ---------------- Building the UI ----------------

    void Build(int[] offer)
    {
        EnsureEventSystem();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        root = new GameObject("Card Picker", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        if (Camera.main != null) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = Camera.main; canvas.planeDistance = 5f; }   // drawn by the game camera, so the retro shader applies
        else canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        RetroStyle.SetUiMode(this, true);   // same retro colours in every biome
        canvas.sortingOrder = MainMenuUI.UiBase + 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080) / 1.25f;   // everything 25% bigger (five cards still fit across the screen)
        scaler.matchWidthOrHeight = 0.5f;

        // Dim backdrop
        var back = NewRect("Backdrop", root.transform);
        Stretch(back);
        AddImage(back, Dim);
        backdrop = back.gameObject.AddComponent<CanvasGroup>();
        backdrop.alpha = 0f;

        // Title
        var title = NewRect("Title", back);
        Anchor(title, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1200, 90));
        AddText(title, "CHOOSE AN UPGRADE", 64, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        var sub = NewRect("Subtitle", back);
        Anchor(sub, new Vector2(0.5f, 0.5f), new Vector2(0, 262), new Vector2(1200, 50));
        AddText(sub, "You lost the round - pick one (click or press 1-5)", 28, FontStyle.Normal, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter);

        // Row of cards
        var row = NewRect("Cards", back);
        Anchor(row, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1800, CardH + 60));
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = Spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        for (int i = 0; i < offer.Length; i++)
        {
            var def = CardLibrary.Get(offer[i]);
            if (def == null) continue;
            int id = offer[i];
            int slotIndex = cards.Count;
            cards.Add(BuildCard(row, def, i, () => Pick(id, slotIndex)));
        }
    }

    CardButton BuildCard(Transform parent, CardDefinition def, int index, Action onPick)
    {
        // Slot: takes part in the layout. Visual: the part that animates (so hover scaling never moves its neighbours).
        var slot = NewRect("Card " + (index + 1), parent);
        slot.sizeDelta = new Vector2(CardW, CardH);
        var group = slot.gameObject.AddComponent<CanvasGroup>();

        var visual = NewRect("Visual", slot);
        Stretch(visual);

        // Border (card colour) + dark panel inset inside it
        var border = NewRect("Border", visual);
        Stretch(border);
        AddImage(border, def.color);
        var panel = NewRect("Panel", border);
        Stretch(panel, 5f);
        AddImage(panel, Panel);

        // Header band with the card name
        var header = NewRect("Header", panel);
        header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1);
        header.pivot = new Vector2(0.5f, 1);
        header.sizeDelta = new Vector2(0, HeaderH);
        header.anchoredPosition = Vector2.zero;
        AddImage(header, def.color);

        var name = NewRect("Name", header);
        Stretch(name, 14f);
        var nameText = AddText(name, def.displayName.ToUpper(), 40, FontStyle.Bold, new Color(0.08f, 0.08f, 0.1f), TextAnchor.MiddleCenter);
        nameText.resizeTextForBestFit = true;
        nameText.resizeTextMinSize = 18;
        nameText.resizeTextMaxSize = 40;

        // Number badge
        var badge = NewRect("Number", header);
        badge.anchorMin = badge.anchorMax = new Vector2(0, 1);
        badge.pivot = new Vector2(0, 1);
        badge.anchoredPosition = new Vector2(10, -6);
        badge.sizeDelta = new Vector2(40, 30);
        AddText(badge, (index + 1).ToString(), 26, FontStyle.Bold, new Color(0, 0, 0, 0.45f), TextAnchor.UpperLeft);


        // Description
        var body = NewRect("Description", panel);
        body.anchorMin = Vector2.zero; body.anchorMax = Vector2.one;
        body.offsetMin = new Vector2(22, 70);
        body.offsetMax = new Vector2(-22, -HeaderH - 16);
        AddText(body, def.description, 31, FontStyle.Bold, new Color(0.95f, 0.96f, 1f), TextAnchor.MiddleCenter);

        // Footer hint (fades in on hover)
        var hint = NewRect("Hint", panel);
        hint.anchorMin = new Vector2(0, 0); hint.anchorMax = new Vector2(1, 0);
        hint.pivot = new Vector2(0.5f, 0);
        hint.sizeDelta = new Vector2(0, 56);
        var hintText = AddText(hint, "CLICK TO PICK", 26, FontStyle.Bold, def.color, TextAnchor.MiddleCenter);

        // Card back (face-down): the military roundel on an olive panel. The card flips over to show its face.
        var back = NewRect("Back", visual);
        Stretch(back);
        AddImage(back, new Color(0.85f, 0.81f, 0.63f));
        var backPanel = NewRect("Panel", back);
        Stretch(backPanel, 5f);
        AddImage(backPanel, new Color(0.204f, 0.235f, 0.149f));
        var backLogo = NewRect("Logo", backPanel);
        Anchor(backLogo, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 240));
        AddImage(backLogo, Color.white).sprite = GameLogo.EmblemSprite();

        // The roundel stamp that slams onto the card when it is picked
        var stampRect = NewRect("Stamp", visual);
        Anchor(stampRect, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(220, 220));
        var stamp = AddImage(stampRect, new Color(1, 1, 1, 0));
        stamp.sprite = GameLogo.StampSprite();

        // White flash over the whole card, used by the pick animation
        var flashRect = NewRect("Flash", visual);
        Stretch(flashRect);
        var flash = AddImage(flashRect, new Color(1, 1, 1, 0));

        var button = slot.gameObject.AddComponent<CardButton>();
        button.Init(visual, group, hintText, index * 0.07f, onPick);
        button.flash = flash;
        button.stamp = stamp;
        button.back = back.gameObject;
        // Make the whole slot clickable
        AddImage(slot, new Color(0, 0, 0, 0)).raycastTarget = true;
        return button;
    }


    void Pick(int cardId, int slotIndex)
    {
        if (choosing) return;
        var mm = MatchManager.Instance;
        var nm = NetworkManager.Singleton;
        if (mm == null || nm == null) return;

        // Tell the server straight away; the screen stays up for the pick animation, then closes in Update
        var player = nm.LocalClient?.PlayerObject;
        if (player != null && player.TryGetComponent(out TankUpgrades up)) up.PickCardRpc(cardId);

        choosing = true;
        chooseTimer = 0f;
        for (int i = 0; i < cards.Count; i++) cards[i].Play(i == slotIndex);
    }

    // ---------------- Small uGUI helpers ----------------

    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform r, float inset = 0f)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(inset, inset);
        r.offsetMax = new Vector2(-inset, -inset);
    }

    static void Anchor(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }

    static Image AddImage(RectTransform r, Color c)
    {
        var img = r.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Text AddText(RectTransform r, string text, int size, FontStyle style, Color color, TextAnchor anchor)
    {
        var t = r.gameObject.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = MainMenuUI.Contrast(color);
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        MainMenuUI.Readable(t);
        return t;
    }
}

/// One card: slides in with a delay, lifts and grows on hover, fires a callback on click.
public class CardButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    RectTransform visual;
    CanvasGroup group;
    Text hint;
    float delay, age, scale = 1f, lift;
    bool hover;
    Action onPick;
    public Image flash, stamp;
    public GameObject back;   // the face-down side
    bool ready, flipSound;     // ready: flipped over, so it can be picked
    bool stamped;
    int state;          // 0 = idle, 1 = this card was picked, 2 = another card was picked
    float stateAge;

    /// Start the pick animation: the chosen card flashes and pops, the others drop away.
    public void Play(bool chosen) { state = chosen ? 1 : 2; stateAge = 0f; hover = false; stamped = false; if (back != null) back.SetActive(false); }

    public void Init(RectTransform visual, CanvasGroup group, Text hint, float delay, Action onPick)
    {
        this.visual = visual; this.group = group; this.hint = hint; this.delay = delay; this.onPick = onPick;
        group.alpha = 0f;
    }

    public void Click()
    {
        if (state != 0 || !ready) return;   // not while it is still face-down
        Sfx.CardSelect();
        onPick?.Invoke();
    }

    public void OnPointerEnter(PointerEventData e) { if (state == 0 && ready && !hover) { Sfx.CardHover(); hover = true; } }
    public void OnPointerExit(PointerEventData e) => hover = false;
    public void OnPointerClick(PointerEventData e) => Click();

    void Update()
    {
        age += Time.unscaledDeltaTime;

        if (state != 0)
        {
            stateAge += Time.unscaledDeltaTime;
            if (state == 1)
            {
                // Chosen card: white flash, quick pop up and larger, then it fades out
                float pop = 1f - Mathf.Pow(1f - Mathf.Clamp01(stateAge / 0.25f), 3f);
                visual.localScale = Vector3.one * Mathf.Lerp(1.08f, 1.3f, pop);
                visual.anchoredPosition = new Vector2(0f, Mathf.Lerp(22f, 60f, pop));
                if (flash != null) flash.color = new Color(1, 1, 1, Mathf.Clamp01(1f - stateAge / 0.3f) * 0.9f);

                // The diamond stamp slams down onto the card (big and tilted at first, then it lands), with a thump
                if (stamp != null)
                {
                    float st = Mathf.Clamp01((stateAge - 0.12f) / 0.14f);
                    float fall = st * st;   // speeds up into the card
                    stamp.rectTransform.localScale = Vector3.one * Mathf.Lerp(3.2f, 1f, fall);
                    stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-28f, -8f, fall));
                    stamp.color = new Color(0.77f, 0.19f, 0.16f, Mathf.Clamp01(st * 3f) * 0.92f);   // red ink
                    if (!stamped && st >= 0.4f) { stamped = true; Sfx.Stamp(); }   // 0.4 = partway through the fall (1 = when it lands)
                }
                group.alpha = 1f - Mathf.Clamp01((stateAge - 0.55f) / 0.3f);
            }
            else
            {
                // The others: sink, shrink and fade
                float t = Mathf.Clamp01(stateAge / 0.35f);
                float e = 1f - Mathf.Pow(1f - t, 2f);
                visual.localScale = Vector3.one * Mathf.Lerp(1f, 0.85f, e);
                visual.anchoredPosition = new Vector2(0f, -120f * e);
                group.alpha = 1f - e;
            }
            return;
        }

        // Face-down at first (slides in showing the logo), then flips over to show the card
        float flipStart = delay + 0.35f + 0.2f;
        float f = Mathf.Clamp01((age - flipStart) / 0.3f);
        float flipX = Mathf.Abs(Mathf.Cos(f * Mathf.PI));   // 1 -> 0 (edge on) -> 1
        if (back != null) back.SetActive(f < 0.5f);
        if (f >= 0.5f && !flipSound) { flipSound = true; Sfx.CardHover(); }
        ready = f >= 1f;
        if (!ready) hover = false;

        float k = Mathf.Clamp01((age - delay) / 0.35f);
        float eased = 1f - Mathf.Pow(1f - k, 3f);            // ease-out

        float dt = Time.unscaledDeltaTime * 14f;
        scale = Mathf.Lerp(scale, hover ? 1.08f : 1f, dt);
        lift = Mathf.Lerp(lift, hover ? 22f : 0f, dt);

        group.alpha = eased;
        visual.localScale = new Vector3(scale * flipX, scale, 1f);
        visual.anchoredPosition = new Vector2(0f, Mathf.Lerp(-110f, 0f, eased) + lift);

        var c = hint.color;
        c.a = Mathf.Lerp(c.a, hover ? 1f : 0.25f, dt);
        hint.color = c;
    }
}
