using System.Collections;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Scripted cold open for the trailer. Runs on its own in the TrailerColdOpen scene: no network, no input.
///
///   1. Quiet arena. Red tank on the right, looking left.
///   2. Green tank walks in from the left, stops well short, and plinks three weak shots at it.
///   3. Red tank just stares, then starts charging a shot.
///   4. Green tank watches for a couple of seconds, then backs away one nervous "step" at a time,
///      turns 180 degrees and bolts while red slowly stalks after.
///
/// The tanks are puppets built from the real Tank prefab (network scripts stripped), so they look exactly like the game.
/// Press R to replay. Every timing is a field on this component, so you can tweak it in the Inspector.
public class TrailerColdOpen : MonoBehaviour
{
    [Header("Look")]
    [SerializeField] int biome = Levels.Desert;            // 0 Industrial, 1 Desert, 2 Ice, 3 Castle
    [SerializeField] float cameraStartSize = 5f;
    [SerializeField] float cameraEndSize = 4.6f;           // slow push-in over the whole scene
    [SerializeField] float cameraPushSeconds = 20f;
    [SerializeField] bool hideCursor = true;
    [SerializeField] bool gameMusic = false;               // the real music is off by default: add your own in the edit

    [Header("Layout")]
    [SerializeField] float redX = 5.5f;                    // tank 1 (right)
    [SerializeField] float greenStartX = -10.5f;           // tank 2 starts off-screen left
    [SerializeField] float greenStopX = 0.3f;              // ...and stops here (5.2 units from red)

    [Header("Timing (seconds)")]
    [SerializeField] float blackHold = 0.3f;
    [SerializeField] float fadeIn = 1.4f;
    [SerializeField] float lonelyHold = 1.2f;              // red alone, staring left
    [SerializeField] float greenWalkSpeed = 3f;
    [SerializeField] float pauseBeforeShooting = 0.7f;
    [SerializeField] int plinkCount = 3;
    [SerializeField] float plinkInterval = 0.2f;
    [SerializeField] float damagePerPlink = 0.05f;         // fraction of red's health each weak shot takes (0.05 x 3 = 15%)
    [SerializeField] int healthBarBiome = Levels.Desert;     // the health bar's backing borrows this biome's wall colour: 0 Industrial, 1 Desert, 2 Ice, 3 Castle
    [SerializeField] float healthBarSeconds = 3f;          // red's health bar stays up this long once shown, then fades
    [SerializeField] float lastShotLandsAfter = 2f;        // pause after the last shot before the health bar appears (the bullet lands about 0.4 s in)
    [SerializeField] float redStare = 2f;                  // after the health bar appears, red does nothing for this long, then starts charging
    [SerializeField] float chargeSeconds = 1.6f;           // red's charge (the game's is 1.0)
    [SerializeField] float greenWatchesCharge = 2f;
    [SerializeField] int backSteps = 3;
    [SerializeField] float stepDistance = 0.5f;
    [SerializeField] float stepSeconds = 0.2f;
    [SerializeField] float stepPause = 0.4f;
    [SerializeField] float panicPause = 0.5f;              // beat between the last step and the turn
    [SerializeField] float turnDegreesPerSecond = 540f;
    [SerializeField] float greenRunSpeed = 7f;
    [SerializeField] float redChaseSpeed = 3.5f;
    [SerializeField] float endHold = 0.7f;                 // after green has left the frame
    [SerializeField] float laserFadeLead = 0.4f;           // the laser sound starts fading this long before the picture does
    [SerializeField] float fadeOut = 1.2f;

    [Header("Audio")]
    [SerializeField, Range(0f, 1f)] float shootVolume = 0.35f;

    Camera cam;
    Image fade;
    Sprite square;
    TrailerTank red, green;
    AudioClip[] shootClips;
    AudioSource shotSrc;
    float startTime;
    bool done;

    void Awake()
    {
        Application.targetFrameRate = 60;
        cam = Camera.main;
        square = Sprite.Create(TankController.GetSquare(), new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // a 1 x 1 unit square
        shotSrc = gameObject.AddComponent<AudioSource>();
        shotSrc.playOnAwake = false;
        shotSrc.spatialBlend = 0f;
    }

    void Start()
    {
        // The game boots a splash screen and music player in every scene; the trailer wants neither
        var splash = FindFirstObjectByType<QubitSplash>();
        if (splash != null) DestroyImmediate(splash.gameObject);
        if (!gameMusic)
        {
            var music = FindFirstObjectByType<MusicPlayer>();
            if (music != null) DestroyImmediate(music.gameObject);
        }
        if (hideCursor) Cursor.visible = false;
        RetroStyle.SetBiome(biome);

        BuildArena();
        BuildFade();

        var prefab = FindTankPrefab();
        if (prefab == null) { Debug.LogError("TrailerColdOpen: could not find the Tank prefab (Assets/Prefabs/Tank.prefab)."); return; }
        red = TrailerTank.Create(prefab, "Tank 1 (red)", TankController.ColorFor(1), new Vector2(redX, 0f), 180f, out shootClips);
        green = TrailerTank.Create(prefab, "Tank 2 (green)", TankController.ColorFor(0), new Vector2(greenStartX, 0f), 0f, out _);
        Destroy(prefab.transform.parent.gameObject);   // the template and its holder are no longer needed

        startTime = Time.time;
        StartCoroutine(Run());
    }

    void Update()
    {
        if (cam != null)
        {
            float k = Mathf.SmoothStep(0f, 1f, (Time.time - startTime) / Mathf.Max(0.01f, cameraPushSeconds));
            cam.orthographicSize = Mathf.Lerp(cameraStartSize, cameraEndSize, k);
        }
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Replay();
    }

    static void Replay()
    {
        var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        // (works even though the scene isn't in Build Settings)
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        SceneManager.LoadScene(scene.name);
#endif
    }

    // ================================================================ The scene

    IEnumerator Run()
    {
        SetFade(1f);
        yield return new WaitForSeconds(blackHold);
        yield return FadeTo(0f, fadeIn);
        yield return new WaitForSeconds(lonelyHold);

        // Green walks in and stops a respectful distance away
        yield return MoveX(green, greenStopX, greenWalkSpeed, false);
        yield return new WaitForSeconds(pauseBeforeShooting);

        // Three quick, pathetic shots
        for (int i = 0; i < plinkCount; i++)
        {
            Shoot(green, red);
            yield return new WaitForSeconds(plinkInterval);
        }

        // Last shot lands, THEN the health bar appears, showing red barely lost anything
        yield return new WaitForSeconds(lastShotLandsAfter);
        var bar = Levels.Biomes[Mathf.Clamp(healthBarBiome, 0, Levels.Biomes.Length - 1)];
        red.ShowHealthBar(healthBarSeconds, Color.black, bar.wall);   // black outline; the backing borrows the biome's wall colour

        // Red just stares for a moment... then starts charging
        yield return new WaitForSeconds(redStare);
        red.StartCharge(chargeSeconds);
        yield return new WaitForSeconds(greenWatchesCharge);

        // Green backs away, one step at a time, never taking its eyes off red
        for (int i = 0; i < backSteps; i++)
        {
            yield return Step(green, -stepDistance, stepSeconds);
            yield return new WaitForSeconds(stepPause);
        }
        yield return new WaitForSeconds(panicPause);

        // Turn around and run. Red slowly follows, charge still held.
        StartCoroutine(Chase());
        yield return Turn(green, 180f, turnDegreesPerSecond);
        float leaveX = cam.transform.position.x - cam.orthographicSize * cam.aspect - 2f;
        yield return MoveX(green, leaveX, greenRunSpeed, true);
        green.gameObject.SetActive(false);

        float lead = Mathf.Min(laserFadeLead, endHold);
        yield return new WaitForSeconds(endHold - lead);
        red.FadeOutChargeSound(fadeOut);   // the laser hum starts fading a little before the picture does
        yield return new WaitForSeconds(lead);
        yield return FadeTo(1f, fadeOut);
        done = true;
    }

    IEnumerator Chase()
    {
        while (!done && red.transform.position.x > -30f)
        {
            red.transform.position += Vector3.left * (redChaseSpeed * Time.deltaTime);
            red.sound.Drive(redChaseSpeed);
            yield return null;
        }
        red.sound.Drive(0f);
    }

    // ================================================================ Moves

    IEnumerator MoveX(TrailerTank t, float targetX, float speed, bool dust)
    {
        float nextDust = 0f;
        while (!Mathf.Approximately(t.transform.position.x, targetX))
        {
            var p = t.transform.position;
            float dir = Mathf.Sign(targetX - p.x);
            p.x = Mathf.MoveTowards(p.x, targetX, speed * Time.deltaTime);
            t.transform.position = p;
            t.sound.Drive(speed);
            if (dust && Time.time >= nextDust) { nextDust = Time.time + 0.04f; t.Dust(Vector2.right * dir); }
            yield return null;
        }
        t.sound.Drive(0f);   // arrived: the sound stops on this exact frame
    }

    /// One nervous shuffle: a short ease-out move with a couple of dust puffs, then it stops dead.
    IEnumerator Step(TrailerTank t, float dx, float seconds)
    {
        Vector3 a = t.transform.position, b = a + Vector3.right * dx;
        t.Dust(Vector2.right * Mathf.Sign(dx));
        for (float e = 0f; e < seconds; e += Time.deltaTime)
        {
            float k = e / seconds;
            t.transform.position = Vector3.Lerp(a, b, 1f - (1f - k) * (1f - k));   // ease out: quick shove, soft stop
            t.sound.Drive(2f * (1f - k) * Mathf.Abs(dx) / seconds);                 // the matching speed (the slope of that curve)
            yield return null;
        }
        t.transform.position = b;
        t.sound.Drive(0f);
    }

    IEnumerator Turn(TrailerTank t, float targetAngle, float degreesPerSecond)
    {
        while (Mathf.Abs(Mathf.DeltaAngle(t.hull.eulerAngles.z, targetAngle)) > 0.5f)
        {
            float step = degreesPerSecond * Time.deltaTime;
            t.hull.rotation = Quaternion.Euler(0, 0, Mathf.MoveTowardsAngle(t.hull.eulerAngles.z, targetAngle, step));
            t.turret.rotation = Quaternion.Euler(0, 0, Mathf.MoveTowardsAngle(t.turret.eulerAngles.z, targetAngle, step * 1.5f));
            yield return null;
        }
        t.hull.rotation = t.turret.rotation = Quaternion.Euler(0, 0, targetAngle);
    }

    // ================================================================ Shooting

    void Shoot(TrailerTank from, TrailerTank target)
    {
        Vector2 dir = from.turret.right;
        Vector2 pos = from.muzzle.position;
        TrailerBullet.Spawn(pos, dir, 14f, target, this);
        from.Kick(dir);
        Fx.Spray(pos, dir, 6, new Color(1f, 0.9f, 0.4f), 5f, 22f, 0.5f, 0.2f);

        if (shootClips != null && shootClips.Length > 0)
        {
            shotSrc.pitch = Random.Range(0.94f, 1.06f);
            shotSrc.PlayOneShot(shootClips[Random.Range(0, shootClips.Length)], shootVolume);
        }
    }

    /// A weak bullet landed: a few sparks, a quick white blink and a tiny plink. No flinch, no shake.
    public void OnBulletHit(Vector2 position, TrailerTank victim)
    {
        Fx.Burst(position, 3, Color.white, 3f, 0.6f);
        if (victim != null) { victim.Blink(0.05f); victim.Hurt(damagePerPlink); }
        Sfx.TankHit(false);
    }

    // ================================================================ Setup helpers

    void BuildArena()
    {
        var b = Levels.Biomes[Mathf.Clamp(biome, 0, Levels.Biomes.Length - 1)];
        if (cam != null) cam.backgroundColor = b.outside;
        const float halfH = 4.2f, length = 80f;
        Quad("Floor", Vector2.zero, new Vector2(length, halfH * 2f), b.floor, -20);
        Quad("Border Top", new Vector2(0, halfH + 0.5f), new Vector2(length, 1f), b.wall, -3);
        Quad("Border Bottom", new Vector2(0, -halfH - 0.5f), new Vector2(length, 1f), b.wall, -3);   // ("Border", not "Wall", so ArenaTheme leaves it alone)
    }

    SpriteRenderer Quad(string name, Vector2 pos, Vector2 size, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square; sr.color = color; sr.sortingOrder = order;
        return sr;
    }

    // The fade is a screen-space UI overlay, not a sprite: the retro shader posterizes everything in the scene to ~8 brightness
    // levels, which would make a sprite fade step through 8 visible shades. Overlay UI is drawn after that, so it stays smooth.
    void BuildFade()
    {
        var canvasGo = new GameObject("Fade Canvas", typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5000;

        var imgGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
        imgGo.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)imgGo.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        fade = imgGo.GetComponent<Image>();
        fade.raycastTarget = false;
        SetFade(1f);
    }

    void SetFade(float a) { if (fade != null) fade.color = new Color(0, 0, 0, a); }

    IEnumerator FadeTo(float target, float seconds)
    {
        float from = fade.color.a;
        for (float e = 0f; e < seconds; e += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, e / seconds)));
            yield return null;
        }
        SetFade(target);
    }

    // The prefab is loaded as an inactive instance so none of its scripts run before they are stripped.
    GameObject FindTankPrefab()
    {
        GameObject prefab = null;
#if UNITY_EDITOR
        prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Tank.prefab");
#endif
        if (prefab == null)
        {
            var nm = FindFirstObjectByType<NetworkManager>();
            if (nm != null) prefab = nm.NetworkConfig.PlayerPrefab;
        }
        if (prefab == null) return null;
        var holder = new GameObject("Tank template holder");
        holder.SetActive(false);
        return Instantiate(prefab, holder.transform);
    }
}

/// A tank that is only a pair of sprites: moved and aimed by the trailer script, no networking or physics.
public class TrailerTank : MonoBehaviour
{
    public Transform hull, turret, muzzle;
    public TankMoveSound sound;
    SpriteRenderer[] renderers;
    Color[] baseColors;
    Vector3 turretRest, recoil;

    // Health bar (same look as the game's: dark back, fill that goes red -> green, over the tank)
    Image barOutline, barBack, barFill, barDamage;   // screen-space UI, so the retro shader (a full-screen effect on the scene) doesn't touch it
    Color barOutlineColor = Color.white, barBackColor = new Color(0.05f, 0.05f, 0.08f, 1f);
    float health = 1f, barTimer;
    const float BarFadeTime = 0.25f;
    const float DamageWipeSeconds = 0.6f;   // how long the red damage spot takes to wipe in, right to left
    float damageReveal;                     // 0 = no red yet, 1 = the whole lost part is red

    // Muzzle flash
    SpriteRenderer flash;
    float flashLeft;

    // Charge effect (a copy of the Overcharge card's orb so it looks identical)
    bool charging;
    float chargeStart, chargeLength = 1f;
    GameObject chargeRoot;
    SpriteRenderer chargeOrb, chargeGlow;
    SpriteRenderer[] chargeRings;
    ParticleSystem chargeParticles;
    bool chargeWasFull;
    AudioSource chargeSrc;
    bool laserLoop;
    const float LaserPitchMin = 2f, LaserPitchMax = 2.6f;   // same speeds as the real game

    /// Builds a puppet from the (inactive) template, strips the network scripts and activates it.
    public static TrailerTank Create(GameObject template, string name, Color color, Vector2 position, float angle, out AudioClip[] shootClips)
    {
        var go = Instantiate(template, template.transform.parent);
        go.name = name;

        shootClips = null;
        var turretScript = go.GetComponent<TankTurret>();
        if (turretScript != null)
        {
            var f = typeof(TankTurret).GetField("shootClips", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) shootClips = f.GetValue(turretScript) as AudioClip[];
        }

        // Strip every script (NetworkObject last), then the physics, so it is just sprites
        NetworkObject no = null;
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb is NetworkObject n) no = n;
            else if (mb != null) DestroyImmediate(mb);
        }
        if (no != null) DestroyImmediate(no);
        foreach (var c in go.GetComponentsInChildren<Collider2D>(true)) DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Rigidbody2D>(true)) DestroyImmediate(r);

        go.transform.SetParent(null, true);
        go.transform.position = position;
        var t = go.AddComponent<TrailerTank>();
        t.sound = go.AddComponent<TankMoveSound>();
        t.sound.Drive(0f);
        t.hull = Find(go.transform, "Hull");
        t.turret = Find(go.transform, "Turret");
        t.muzzle = Find(go.transform, "Muzzle");
        t.hull.rotation = t.turret.rotation = Quaternion.Euler(0, 0, angle);
        t.turretRest = t.turret.localPosition;
        t.Tint(color);

        t.renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
        t.baseColors = new Color[t.renderers.Length];
        for (int i = 0; i < t.renderers.Length; i++) t.baseColors[i] = t.renderers[i].color;
        go.SetActive(true);
        return t;
    }

    static Transform Find(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return root;
    }

    // Same colours TankController applies to a spawned player
    void Tint(Color c)
    {
        foreach (var r in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.name == "Hull") r.color = c;
            else if (r.name == "Turret Base") r.color = new Color(Mathf.Min(1f, c.r * 1.24f), Mathf.Min(1f, c.g * 1.24f), Mathf.Min(1f, c.b * 1.24f), 1f);
            else if (r.name == "Barrel") r.color = new Color(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 1f);
            else if (r.name.StartsWith("Tread")) r.color = new Color(c.r * 0.45f, c.g * 0.45f, c.b * 0.45f, 1f);
        }
    }

    void Update()
    {
        // Barrel recoil recovers
        recoil = Vector3.Lerp(recoil, Vector3.zero, 20f * Time.deltaTime);
        turret.localPosition = turretRest + transform.InverseTransformVector(recoil);

        if (flash != null && flash.enabled)
        {
            flashLeft -= Time.deltaTime;
            if (flashLeft <= 0f) flash.enabled = false;
            else
            {
                flash.transform.localScale *= 1f - 6f * Time.deltaTime;
                var c = flash.color; c.a = 0.9f * (flashLeft / 0.07f); flash.color = c;
            }
        }

        UpdateBar();
        if (charging) ShowCharge(Mathf.Clamp01((Time.time - chargeStart) / chargeLength));
    }

    public void Kick(Vector2 dir)
    {
        recoil = -(Vector3)dir.normalized * 0.15f;
        if (flash == null)
        {
            var go = new GameObject("Muzzle Flash");
            go.transform.SetParent(muzzle, false);
            flash = go.AddComponent<SpriteRenderer>();
            flash.sprite = Fx.Circle; flash.sortingOrder = 9;
        }
        flashLeft = 0.07f;
        flash.enabled = true;
        flash.transform.localScale = Vector3.one * 0.5f;
        flash.color = new Color(1f, 0.95f, 0.7f, 0.9f);
    }

    /// Takes `fraction` (0..1) off the health. The bar stays hidden until ShowHealthBar.
    public void Hurt(float fraction) => health = Mathf.Max(0.02f, health - fraction);

    /// Shows the bar for `holdSeconds` (then it fades). It slides from full down to the current health.
    public void ShowHealthBar(float holdSeconds, Color outline, Color back)
    {
        if (barBack == null) BuildBar();
        barOutlineColor = outline; barBackColor = new Color(back.r * 0.5f, back.g * 0.5f, back.b * 0.5f, 1f);   // (the biome's wall colour, darkened)
        barTimer = holdSeconds + BarFadeTime;
        damageReveal = 0f;   // the red spot wipes in from the right
    }

    void BuildBar()
    {
        var canvasGo = new GameObject("Health Bar Canvas", typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 4000;   // above the scene, below the fade

        Image Part(string n, int order)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;   // positioned in screen pixels from the bottom-left corner
            rt.pivot = new Vector2(0.5f, 0.5f);
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }
        barOutline = Part("HealthBar Outline", 0);
        barBack = Part("HealthBar Back", 1);
        barFill = Part("HealthBar Fill", 2);
        barDamage = Part("HealthBar Damage", 3);   // (drawn on top of the fill)
    }

    const float RetroLines = 270f;   // the game's pixel grid (RetroStyle: height = 270 virtual lines)

    // Positions a rectangle given in whole game pixels (cells): left/bottom corner and size
    static void PlaceCells(Image img, float left, float bottom, float w, float h, float cell)
    {
        var rt = (RectTransform)img.transform;
        rt.anchoredPosition = new Vector2((left + w * 0.5f) * cell, (bottom + h * 0.5f) * cell);
        rt.sizeDelta = new Vector2(w * cell, h * cell);
    }

    void UpdateBar()
    {
        if (barBack == null) return;
        barTimer -= Time.deltaTime;
        bool show = barTimer > 0f && gameObject.activeInHierarchy;
        barOutline.enabled = barBack.enabled = barFill.enabled = barDamage.enabled = show;
        if (!show) return;

        float f = health;   // the fill is already at its final value; the damage then wipes in over the lost part
        damageReveal = Mathf.MoveTowards(damageReveal, 1f, Time.deltaTime / DamageWipeSeconds);
        float a = Mathf.Clamp01(barTimer / BarFadeTime);

        // World size -> screen pixels, following the (zooming) camera
        var cam = Camera.main;
        if (cam == null) return;
        float ppu = Screen.height / (2f * cam.orthographicSize);
        float cell = Screen.height / RetroLines;   // one game pixel, in screen pixels
        Vector2 top = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.0f);

        // Everything is worked out in whole game pixels, so the bar is exactly as chunky as the rest of the screen:
        // a fill, a 1-pixel dark margin round it, and a 1-pixel outline round that.
        float fillMax = Mathf.Max(4f, Mathf.Round(1.0f * ppu / cell));          // full-health fill width
        float fillW = Mathf.Max(1f, Mathf.Round(fillMax * f));
        float fillH = Mathf.Max(2f, Mathf.Round(0.12f * ppu / cell));
        float backW = fillMax + 2f, backH = fillH + 2f;
        float left = Mathf.Round(top.x / cell - backW * 0.5f);                  // back's left edge
        float bottom = Mathf.Round(top.y / cell - backH * 0.5f);
        PlaceCells(barOutline, left - 1f, bottom - 1f, backW + 2f, backH + 2f, cell);
        PlaceCells(barBack, left, bottom, backW, backH, cell);
        PlaceCells(barFill, left + 1f, bottom + 1f, fillMax, fillH, cell);   // the green fill always spans the whole bar; the red wipes over it

        // Red spot: covers the lost part of the bar. It wipes in from the right edge over the green, up to where the health now ends.
        float lostW = fillMax - fillW;
        float redW = Mathf.Round(lostW * Mathf.SmoothStep(0f, 1f, damageReveal));
        barDamage.enabled = redW >= 1f;
        PlaceCells(barDamage, left + 1f + fillMax - redW, bottom + 1f, Mathf.Max(1f, redW), fillH, cell);
        var red = new Color(0.85f, 0.1f, 0.1f); red.a = a; barDamage.color = red;

        var back = barBackColor; back.a = a; barBack.color = back;
        var outline = barOutlineColor; outline.a = a; barOutline.color = outline;
        float shown = 1f - (1f - f) * Mathf.SmoothStep(0f, 1f, damageReveal);   // the health the bar is showing right now (full, until the red wipes in)
        var fill = Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.9f, 0.4f), shown); fill.a = a;
        barFill.color = fill;
    }

    public void Blink(float seconds) => StartCoroutine(BlinkRoutine(seconds));

    IEnumerator BlinkRoutine(float seconds)
    {
        foreach (var r in renderers) if (r != null && r != flash) r.color = Color.white;
        yield return new WaitForSeconds(seconds);
        for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null) renderers[i].color = baseColors[i];
    }

    /// Kicks up a pair of dust puffs behind the tank (the dash dust, travelling in `moveDir`).
    public void Dust(Vector2 moveDir)
    {
        Vector2 pos = transform.position;
        Vector2 perp = new Vector2(-moveDir.y, moveDir.x);
        for (int side = -1; side <= 1; side += 2)
            Fx.Burst(pos - moveDir * 0.5f + perp * (side * 0.5f), 2, Color.white, 0.9f, 1.1f);
    }

    // ---------------------------------------------------------------- Charging

    public void StartCharge(float seconds)
    {
        charging = true;
        chargeStart = Time.time;
        chargeLength = Mathf.Max(0.1f, seconds);

        var laser = Sfx.Pick(Sfx.Bank != null ? Sfx.Bank.laserLoop : null);
        var clip = laser != null ? laser : Sfx.Pick(Sfx.Bank != null ? Sfx.Bank.charge : null);
        if (clip == null) return;
        laserLoop = laser != null;
        if (chargeSrc == null)
        {
            chargeSrc = gameObject.AddComponent<AudioSource>();
            chargeSrc.playOnAwake = false;
            chargeSrc.spatialBlend = 0f;
        }
        chargeSrc.clip = clip;
        chargeSrc.loop = laserLoop;
        chargeSrc.pitch = laserLoop ? LaserPitchMin : Mathf.Clamp(clip.length / chargeLength, 0.5f, 1f);   // (old one-shot: stretched over the longer charge)
        chargeSrc.volume = Sfx.ChargeVol * GameAudio.Sfx;
        chargeSrc.Play();
    }

    /// Fades the charge sound to silence (the orb keeps glowing), then stops it.
    public void FadeOutChargeSound(float seconds) { if (chargeSrc != null) StartCoroutine(FadeSound(seconds)); }

    IEnumerator FadeSound(float seconds)
    {
        float from = chargeSrc.volume;
        for (float e = 0f; e < seconds; e += Time.deltaTime)
        {
            chargeSrc.volume = Mathf.Lerp(from, 0f, e / seconds);
            yield return null;
        }
        chargeSrc.Stop();
    }

    public void StopCharge()
    {
        charging = false;
        if (chargeRoot != null) chargeRoot.SetActive(false);
        if (chargeSrc != null) chargeSrc.Stop();
        chargeWasFull = false;
    }

    void ShowCharge(float charge)
    {
        if (chargeRoot == null) BuildChargeFx();
        chargeRoot.SetActive(true);

        bool full = charge >= 1f;
        if (chargeSrc != null && laserLoop) chargeSrc.pitch = Mathf.Lerp(LaserPitchMin, LaserPitchMax, charge);
        Color cool = new Color(1f, 0.9f, 0.4f), hot = new Color(1f, 0.3f, 0.2f);
        Color col = Color.Lerp(cool, hot, charge);

        float pulse = full ? 1f + 0.15f * Mathf.Sin(Time.time * 30f) : 1f + 0.06f * Mathf.Sin(Time.time * 40f) * charge;
        chargeOrb.transform.localScale = Vector3.one * Mathf.Lerp(0.08f, 0.4f, charge) * pulse;
        chargeOrb.color = Color.Lerp(col, Color.white, 0.35f + 0.4f * charge);

        chargeGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.95f, charge) * (1f + 0.1f * Mathf.Sin(Time.time * 18f));
        var g = col; g.a = Mathf.Lerp(0.15f, 0.4f, charge); chargeGlow.color = g;

        float speed = Mathf.Lerp(1.6f, 4f, charge);
        for (int i = 0; i < chargeRings.Length; i++)
        {
            float t = Mathf.Repeat(Time.time * speed + i * 0.5f, 1f);
            chargeRings[i].transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 0.2f, t) * Mathf.Lerp(0.6f, 1f, charge);
            var rc = col; rc.a = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(0.35f, 0.9f, charge);
            chargeRings[i].color = rc;
        }

        var em = chargeParticles.emission;
        em.rateOverTime = Mathf.Lerp(10f, 60f, charge);
        var main = chargeParticles.main;
        main.startColor = Color.Lerp(Color.white, col, 0.5f);

        if (full && !chargeWasFull)
        {
            Vector2 p = chargeRoot.transform.position;
            Fx.Ring(p, 0.8f, hot, 0.25f);
            Fx.Burst(p, 10, Color.white, 5f, 0.8f);
        }
        chargeWasFull = full;
    }

    void BuildChargeFx()
    {
        chargeRoot = new GameObject("Charge Fx");
        chargeRoot.transform.SetParent(muzzle, false);

        SpriteRenderer Part(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(chargeRoot.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = order;
            return sr;
        }

        chargeGlow = Part("Glow", Fx.Circle, 6);
        chargeOrb = Part("Orb", Fx.Circle, 8);
        chargeRings = new[] { Part("Ring A", Fx.RingSprite, 7), Part("Ring B", Fx.RingSprite, 7) };

        var ps = new GameObject("Charge Particles");
        ps.transform.SetParent(chargeRoot.transform, false);
        chargeParticles = ps.AddComponent<ParticleSystem>();
        chargeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = chargeParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        main.maxParticles = 120;
        var shape = chargeParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.7f; shape.radiusThickness = 0f;
        var vel = chargeParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = 0f; vel.y = 0f; vel.z = 0f;
        vel.radial = -0.7f / 0.3f;
        var size = chargeParticles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.2f)));
        var psr = ps.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = TankController.GetSquare() };
        psr.sortingOrder = 9;
        chargeParticles.Play();
    }
}

/// The regular yellow pill-shaped shell, flying straight at a target tank.
public class TrailerBullet : MonoBehaviour
{
    Vector2 velocity;
    TrailerTank target;
    TrailerColdOpen director;
    float life = 3f;

    public static void Spawn(Vector2 position, Vector2 direction, float speed, TrailerTank target, TrailerColdOpen director)
    {
        var go = new GameObject("Bullet");
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        go.transform.localScale = Vector3.one * 0.25f;

        SpriteRenderer Part(string n, Vector3 scale, Color c, int order, Vector3 pos)
        {
            var p = new GameObject(n);
            p.transform.SetParent(go.transform, false);
            p.transform.localScale = scale;
            p.transform.localPosition = pos;
            var sr = p.AddComponent<SpriteRenderer>();
            sr.sprite = Fx.Circle; sr.color = c; sr.sortingOrder = order;
            return sr;
        }
        Part("Body", new Vector3(1.7f, 0.85f, 1f), new Color(1f, 0.8f, 0.15f), 4, Vector3.zero);
        Part("Shine", new Vector3(0.9f, 0.4f, 1f), new Color(1f, 0.97f, 0.7f), 5, new Vector3(0.12f, 0.05f, 0f));

        var b = go.AddComponent<TrailerBullet>();
        b.velocity = direction.normalized * speed;
        b.target = target;
        b.director = director;
    }

    void Update()
    {
        transform.position += (Vector3)(velocity * Time.deltaTime);
        life -= Time.deltaTime;
        if (target != null && ((Vector2)target.transform.position - (Vector2)transform.position).sqrMagnitude < 0.55f * 0.55f)
        {
            director.OnBulletHit(transform.position, target);
            Destroy(gameObject);
        }
        else if (life <= 0f) Destroy(gameObject);
    }
}
