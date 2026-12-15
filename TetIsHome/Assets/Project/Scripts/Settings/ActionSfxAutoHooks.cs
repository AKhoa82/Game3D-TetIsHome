using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Phat ActionSfx cho hanh dong cua Player / ke dich / tuong tac MA KHONG SUA script cua chung
/// (PlayerCombat, EnemyHealth, BeeAI... la cua ban khac): tu gan vao luc chay va "nghe" trang thai / su kien cong khai.
/// - Danh: vao state LightAttack / HeavyAttack -> tieng vung; ke dich bi tru mau (EnemyHealth.Damaged) -> tieng dam
///   theo don dang danh; ke dich chet -> EnemyDeath. Ne / do / nhay / tiep dat / bi thuong / chet / hoi sinh / ngoi.
/// - Tuong tac: luc bam phim tuong tac, doc dong goi y cua vat dang nhin ("Quet nha", "Mo cua"...) -> tieng tuong ung.
/// - So che: nut trong bang so che ("Rua nguyen lieu", "Bat dau ngam", "Vot ra"...).
/// - Ong (BeeAI.State), chuot (HouseRatAI.State), bay chuot (RatTrap), tieu tien (GameSession.Coins giam = mua).
/// Neu Khoa / Trang sau nay tu goi ActionSfx trong script cua ho thi xoa phan tuong ung o day cho khoi keu doi.
/// </summary>
public class ActionSfxAutoHooks : MonoBehaviour
{
    private const float ScanSeconds = 0.5f;

    private static ActionSfxAutoHooks instance;

    private readonly HashSet<EnemyHealth> hookedEnemies = new HashSet<EnemyHealth>();
    private readonly Dictionary<BeeAI, BeeAI.BeeState> bees = new Dictionary<BeeAI, BeeAI.BeeState>();
    private readonly Dictionary<HouseRatAI, HouseRatAI.RatState> rats = new Dictionary<HouseRatAI, HouseRatAI.RatState>();
    private readonly Dictionary<RatTrap, bool> traps = new Dictionary<RatTrap, bool>();
    private readonly Dictionary<Button, string> buttonLabels = new Dictionary<Button, string>();
    private readonly Dictionary<Object, float> cooldowns = new Dictionary<Object, float>();
    private float scanTimer;
    private int lastCoins = -1;
    private GameSession session;
    private bool firstScan = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null)
            return;
        var go = new GameObject("ActionSfxAutoHooks");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ActionSfxAutoHooks>();
    }

    private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

    private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        scanTimer = 0f;
        firstScan = true; // trap / tien cua map moi: khong keu luc vua vao
        lastCoins = -1;
    }

    private void Update()
    {
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer <= 0f)
        {
            scanTimer = ScanSeconds;
            Scan();
        }

        PollEnemies();
        PollCoins();
    }

    private void LateUpdate()
    {
        // Nho chu tren nut tu khung truoc: luc bam, Act() chay truoc va doi chu ngay
        var dead = new List<Button>();
        foreach (var b in new List<Button>(buttonLabels.Keys))
        {
            if (b == null) { dead.Add(b); continue; }
            var label = b.GetComponentInChildren<Text>(true);
            buttonLabels[b] = label != null ? label.text : "";
        }
        foreach (var b in dead)
            buttonLabels.Remove(b);
    }

    // ------------------------------------------------------------------ tim doi tuong moi

    private void Scan()
    {
        // Chi dung GameSession da co (GameSession.Instance tu tao moi, khong muon tao o man menu)
        if (session == null)
            session = FindFirstObjectByType<GameSession>();

        var combat = FindFirstObjectByType<PlayerCombat>();
        if (combat != null && combat.GetComponent<PlayerActionSfx>() == null)
            combat.gameObject.AddComponent<PlayerActionSfx>();

        foreach (var enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!hookedEnemies.Add(enemy))
                continue;
            var e = enemy;
            enemy.Damaged += _ => OnEnemyDamaged(e);
            enemy.Died += () => ActionSfx.PlayAt(ActionSound.EnemyDeath, e.transform.position);
        }
        hookedEnemies.RemoveWhere(e => e == null);

        foreach (var bee in FindObjectsByType<BeeAI>(FindObjectsSortMode.None))
            if (!bees.ContainsKey(bee)) bees[bee] = bee.State;
        foreach (var rat in FindObjectsByType<HouseRatAI>(FindObjectsSortMode.None))
            if (!rats.ContainsKey(rat)) rats[rat] = rat.State;
        foreach (var trap in FindObjectsByType<RatTrap>(FindObjectsSortMode.None))
        {
            if (traps.ContainsKey(trap))
                continue;
            traps[trap] = trap.HasCaughtRat;
            if (!firstScan)
                ActionSfx.PlayAt(ActionSound.TrapPlace, trap.transform.position);
        }

        // Nut bang so che nguyen lieu
        if (FindFirstObjectByType<IngredientPreparationStation>() != null)
        {
            foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (buttonLabels.ContainsKey(button) || button.GetComponentInParent<Canvas>(true) == null)
                    continue;
                buttonLabels[button] = "";
                var b = button;
                button.onClick.AddListener(() => OnButtonClicked(b));
            }
        }

        firstScan = false;
    }

    // ------------------------------------------------------------------ ke dich

    private void OnEnemyDamaged(EnemyHealth enemy)
    {
        if (enemy == null)
            return;
        var player = PlayerActionSfx.Current;
        ActionSound hit = player != null && player.LastAttackWasHeavy ? ActionSound.HeavyAttack : ActionSound.LightAttack;
        ActionSfx.PlayAt(hit, enemy.transform.position);
        ActionSfx.PlayAt(ActionSound.EnemyHit, enemy.transform.position, 0.7f);
    }

    private void PollEnemies()
    {
        foreach (var bee in new List<BeeAI>(bees.Keys))
        {
            if (bee == null) { bees.Remove(bee); continue; }
            var now = bee.State;
            var before = bees[bee];
            if (now == before)
                continue;
            bees[bee] = now;
            if (now == BeeAI.BeeState.Attack)
                ActionSfx.PlayAt(ActionSound.BeeSting, bee.transform.position);
            else if ((now == BeeAI.BeeState.Alert || now == BeeAI.BeeState.Chase) && Ready(bee, 3f))
                ActionSfx.PlayAt(ActionSound.BeeBuzz, bee.transform.position);
        }

        foreach (var rat in new List<HouseRatAI>(rats.Keys))
        {
            if (rat == null) { rats.Remove(rat); continue; }
            var now = rat.State;
            var before = rats[rat];
            if (now == before)
                continue;
            rats[rat] = now;
            if (now == HouseRatAI.RatState.Attack || now == HouseRatAI.RatState.Sabotage)
                ActionSfx.PlayAt(ActionSound.RatAttack, rat.transform.position);
            else if ((now == HouseRatAI.RatState.Chase || now == HouseRatAI.RatState.Flee) && Ready(rat, 2f))
                ActionSfx.PlayAt(ActionSound.RatSqueak, rat.transform.position);
        }

        foreach (var trap in new List<RatTrap>(traps.Keys))
        {
            if (trap == null) { traps.Remove(trap); continue; }
            bool caught = trap.HasCaughtRat;
            if (caught && !traps[trap])
                ActionSfx.PlayAt(ActionSound.TrapSnap, trap.transform.position);
            traps[trap] = caught;
        }
    }

    private bool Ready(Object key, float seconds)
    {
        if (cooldowns.TryGetValue(key, out float until) && Time.time < until)
            return false;
        cooldowns[key] = Time.time + seconds;
        return true;
    }

    // ------------------------------------------------------------------ tien / nut

    private void PollCoins()
    {
        if (session == null)
        {
            lastCoins = -1;
            return;
        }
        int coins = session.Coins;
        if (lastCoins >= 0 && coins < lastCoins)
            ActionSfx.Play(ActionSound.ShopBuy);
        lastCoins = coins;
    }

    private void OnButtonClicked(Button button)
    {
        buttonLabels.TryGetValue(button, out string label);
        switch (label)
        {
            case "Rửa nguyên liệu": ActionSfx.Play(ActionSound.WashIngredient); break;
            case "Bắt đầu ngâm": ActionSfx.Play(ActionSound.Soak); break;
            case "Vớt ra": ActionSfx.Play(ActionSound.DrainSoaked); break;
            case "Lau sạch lá": ActionSfx.Play(ActionSound.WipeLeaf); break;
            case "Ướp thịt": ActionSfx.Play(ActionSound.Marinate); break;
        }
    }

    /// <summary>Dong goi y tuong tac -> tieng (null = khong keu). Public de test.</summary>
    public static ActionSound? SoundForPrompt(string prompt)
    {
        if (string.IsNullOrEmpty(prompt))
            return null;
        if (prompt == "Mở cửa") return ActionSound.DoorOpen;
        if (prompt == "Đóng cửa") return ActionSound.DoorClose;
        if (prompt == "Quét nhà") return ActionSound.Sweep;
        if (prompt == "Lau bàn") return ActionSound.Wipe;
        if (prompt == "Treo đèn lồng") return ActionSound.LanternHang;
        if (prompt == "Hái lá dong") return ActionSound.HarvestLeaf;
        if (prompt == "Gói bánh") return ActionSound.WrapCake;
        if (prompt == "Đặt nguyên liệu" || prompt == "Bày nguyên liệu cạnh chiếu") return ActionSound.PlaceIngredient;
        if (prompt == "Trải chiếu ra sân") return ActionSound.MatUnroll;
        if (prompt.StartsWith("Cho chó ăn")) return ActionSound.FeedDog;
        if (prompt.StartsWith("Bốc ") || prompt.StartsWith("Lấy thịt")) return ActionSound.TakeIngredient;
        return null;
    }
}

/// <summary>
/// Gan tu dong len Player (ActionSfxAutoHooks). Chay TRUOC PlayerInteraction de con doc duoc vat dang nhin cua khung truoc.
/// </summary>
[DefaultExecutionOrder(-100)]
public class PlayerActionSfx : MonoBehaviour
{
    private static readonly FieldInfo CurrentField =
        typeof(PlayerInteraction).GetField("currentInteractable", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo SecondaryField =
        typeof(PlayerInteraction).GetField("secondaryInteractable", BindingFlags.Instance | BindingFlags.NonPublic);

    public static PlayerActionSfx Current { get; private set; }

    /// <summary>Don danh gan nhat la don manh (de chon tieng dam khi trung).</summary>
    public bool LastAttackWasHeavy { get; private set; }

    private PlayerCombat combat;
    private PlayerInteraction interaction;
    private PlayerSeating seating;
    private CharacterController controller;
    private Animator animator;

    private bool wasDodging, wasBlocking, wasSitting, wasGrounded = true;
    private int lastAttackState;
    private float airTime;
    private float minAirVelocity;
    private int lastHealth = -1;

    private static readonly int LightState = Animator.StringToHash("LightAttack");
    private static readonly int HeavyState = Animator.StringToHash("HeavyAttack");

    private void Awake()
    {
        Current = this;
        combat = GetComponent<PlayerCombat>();
        interaction = GetComponent<PlayerInteraction>();
        seating = GetComponent<PlayerSeating>();
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
    }

    private void OnDestroy()
    {
        if (Current == this)
            Current = null;
    }

    private void Update()
    {
        CheckInteraction();
        CheckCombat();
        CheckMovement();
        CheckHealth();

        bool sitting = seating != null && seating.IsSitting;
        if (sitting && !wasSitting)
            ActionSfx.Play(ActionSound.Sit);
        wasSitting = sitting;
    }

    private void CheckInteraction()
    {
        if (interaction == null || CurrentField == null || !interaction.isActiveAndEnabled)
            return;
        TryPrompt(CurrentField.GetValue(interaction) as Interactable);
        TryPrompt(SecondaryField?.GetValue(interaction) as Interactable);
    }

    private static void TryPrompt(Interactable target)
    {
        if (target == null || !Pressed(target.InteractionKey))
            return;
        var sound = ActionSfxAutoHooks.SoundForPrompt(target.GetPrompt());
        if (sound.HasValue)
            ActionSfx.Play(sound.Value);
    }

    private static bool Pressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return false;
        return key == KeyCode.G ? k.gKey.wasPressedThisFrame
             : key == KeyCode.E ? k.eKey.wasPressedThisFrame
             : k.fKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(key);
#endif
    }

    private void CheckCombat()
    {
        if (combat == null)
            return;

        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : state;
            int attack = next.shortNameHash == LightState || next.shortNameHash == HeavyState ? next.shortNameHash
                       : state.shortNameHash == LightState || state.shortNameHash == HeavyState ? state.shortNameHash : 0;
            if (attack != 0 && attack != lastAttackState)
            {
                LastAttackWasHeavy = attack == HeavyState;
                ActionSfx.Play(ActionSound.WeaponSwing, LastAttackWasHeavy ? 1f : 0.75f);
            }
            lastAttackState = attack;
        }

        bool dodging = combat.IsDodging;
        if (dodging && !wasDodging)
            ActionSfx.Play(ActionSound.Dodge);
        wasDodging = dodging;

        bool blocking = combat.IsBlocking;
        if (blocking && !wasBlocking)
            ActionSfx.Play(ActionSound.Block, 0.6f);
        wasBlocking = blocking;
    }

    private void CheckMovement()
    {
        if (controller == null || !controller.enabled)
            return;

        bool grounded = controller.isGrounded;
        float vy = controller.velocity.y;
        if (!grounded)
        {
            airTime += Time.deltaTime;
            minAirVelocity = Mathf.Min(minAirVelocity, vy);
            if (wasGrounded && vy > 1.5f)
                ActionSfx.Play(ActionSound.Jump);
        }
        else
        {
            // Bo qua rung isGrounded tren doc: chi tinh khi bay du lau va roi that
            if (!wasGrounded && airTime > 0.3f && minAirVelocity < -3f)
                ActionSfx.Play(ActionSound.Land);
            airTime = 0f;
            minAirVelocity = 0f;
        }
        wasGrounded = grounded;
    }

    private void CheckHealth()
    {
        var session = GameSession.Instance;
        if (session == null)
            return;
        int hp = session.Health;
        if (lastHealth >= 0)
        {
            if (hp < lastHealth)
                ActionSfx.Play(hp <= 0 ? ActionSound.PlayerDeath : ActionSound.PlayerHurt);
            else if (lastHealth <= 0 && hp > 0)
                ActionSfx.Play(ActionSound.Respawn);
        }
        lastHealth = hp;
    }
}
