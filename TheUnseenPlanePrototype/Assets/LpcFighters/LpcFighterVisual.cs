using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(500)]
public sealed class LpcFighterVisual : MonoBehaviour
{
    // The source frames all share a 128 px canvas and the same ground anchor.
    const int Cell = 128;
    const float PixelsPerUnit = 28f;
    static readonly Dictionary<string, Sprite[,]> clips = new Dictionary<string, Sprite[,]>();

    int sideRow = 3;
    PerspectiveManager perspective;
    Transform actor;
    SpriteRenderer display;
    PlayerCombat playerCombat;
    EnemyCombat enemyCombat;
    PlayerHealth playerHealth;
    EnemyHealth enemyHealth;
    EnemyAIController ai;
    WeaponController weapons;
    Camera view;
    string skin;
    Vector3 lastPosition, facing;
    float hitUntil, strikeAt, strikeEnd, strikeStart, deathAt;
    bool dead, moving;
    float cycle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    static void Install(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        foreach (var controller in root.GetComponentsInChildren<CharacterController>(true))
        {
            bool enemy = controller.GetComponent<EnemyAIController>() != null;
            Transform model = controller.transform.Find(enemy ? "EnemyModel" : "CharacterModel");
            if (!model || (!enemy && !controller.GetComponent<PlayerMovementController>())) continue;
            if (controller.GetComponentInChildren<LpcFighterVisual>(true)) continue;

            var child = new GameObject(enemy ? "LPC Orc" : "LPC Knight");
            child.layer = model.gameObject.layer;
            child.transform.SetParent(controller.transform, false);
            child.transform.localPosition = controller.center - Vector3.up * controller.height * 0.5f;
            var visual = child.AddComponent<LpcFighterVisual>();
            visual.Bind(controller.transform, enemy);
            var mesh = model.GetComponent<MeshRenderer>();
            if (mesh) mesh.forceRenderingOff = true;
        }
    }

    void Bind(Transform owner, bool enemy)
    {
        actor = owner;
        perspective = FindFirstObjectByType<PerspectiveManager>();
        skin = enemy ? "Warrior" : "Knight";
        lastPosition = actor.position;
        facing = actor.forward;
        display = gameObject.AddComponent<SpriteRenderer>();
        playerCombat = owner.GetComponent<PlayerCombat>();
        enemyCombat = owner.GetComponent<EnemyCombat>();
        playerHealth = owner.GetComponent<PlayerHealth>();
        enemyHealth = owner.GetComponent<EnemyHealth>();
        ai = owner.GetComponent<EnemyAIController>();
        weapons = owner.GetComponent<WeaponController>();
        if (playerCombat)
        {
            playerCombat.AttackStarted += PlayerStrike;
            playerCombat.AttackCancelled += CancelStrike;
        }
        if (ai) ai.StateChanged += EnemyState;
        if (playerHealth) { playerHealth.HealthChanged += HealthChanged; playerHealth.Died += Die; }
        if (enemyHealth) { enemyHealth.HealthChanged += HealthChanged; enemyHealth.Died += Die; }
        if (weapons) { weapons.WeaponChanged += HideWeapon; HideWeapon(weapons.CurrentWeapon); }
    }

    void HideWeapon(WeaponData weapon)
    {
        if (!weapons.EquippedWeaponVisual) return;
        foreach (var mesh in weapons.EquippedWeaponVisual.GetComponentsInChildren<MeshRenderer>(true))
            mesh.forceRenderingOff = true;
    }

    void PlayerStrike(WeaponData weapon, PerspectiveMode mode)
    {
        strikeStart = Time.time;
        strikeAt = strikeStart + weapon.AttackStartupDuration;
        strikeEnd = strikeAt + weapon.AttackActiveDuration + weapon.AttackRecoveryDuration;
        facing = playerCombat.GetFacingDirection(mode);
    }

    void CancelStrike() { strikeEnd = 0; }

    void EnemyState(EnemyAIState state)
    {
        if (state == EnemyAIState.Telegraph || state == EnemyAIState.SlamTelegraph 
            || state == EnemyAIState.StaggerTelegraph) strikeStart = Time.time;
        if (state == EnemyAIState.Attack || 
            state == EnemyAIState.SlamAttack || 
            state == EnemyAIState.StaggerAttack)
        {
            strikeAt = Time.time;
            strikeEnd = strikeAt + 0.32f;
        }
    }

    void HealthChanged(float hp, float max)
    {
        if (hp < max) hitUntil = Time.time + 0.22f;
    }

    void Die()
    {
        dead = true;
        deathAt = Time.unscaledTime;
        if (enemyHealth)
        {
            transform.SetParent(null, true);
            // EnemyHealth removes the gameplay object immediately.
            Destroy(gameObject, 1.1f);
        }
    }

    void OnDestroy()
    {
        if (playerCombat) { playerCombat.AttackStarted -= PlayerStrike; playerCombat.AttackCancelled -= CancelStrike; }
        if (ai) ai.StateChanged -= EnemyState;
        if (playerHealth) { playerHealth.HealthChanged -= HealthChanged; playerHealth.Died -= Die; }
        if (enemyHealth) { enemyHealth.HealthChanged -= HealthChanged; enemyHealth.Died -= Die; }
        if (weapons) weapons.WeaponChanged -= HideWeapon;
    }

    void LateUpdate()
    {
        if (!view || !view.isActiveAndEnabled)
        {
            view = Camera.main;
            if (!view)
                foreach (var candidate in Camera.allCameras)
                    if (candidate.cameraType == CameraType.Game) { view = candidate; break; }
        }
        if (!view) return;
        transform.rotation = view.transform.rotation;
        float now = Time.time;
        bool walking = false;
        Vector3 delta = Vector3.zero;
        if (!dead && actor)
        {
            delta = Vector3.ProjectOnPlane(actor.position - lastPosition, Vector3.up);
            walking = delta.sqrMagnitude > 0.00000001f;
            lastPosition = actor.position;
            if (enemyCombat) facing = enemyCombat.CurrentFacingDirection;
            else if (now >= strikeEnd) facing = actor.forward;
        }
        var forward = Vector3.Cross(view.transform.right, Vector3.up).normalized;
        float angle = Vector3.SignedAngle(forward, facing, Vector3.up);
        // LPC rows are back, left, front, right.
        int dir = (4 - Mathf.RoundToInt(angle / 90f)) % 4;
        if (perspective && perspective.CurrentPerspective == PerspectiveMode.TwoD)
        {
            float horizontal = Vector3.Dot(walking && now >= strikeEnd ? delta.normalized : facing, view.transform.right);
            if (Mathf.Abs(horizontal) > 0.1f) sideRow = horizontal < 0 ? 1 : 3;
            dir = sideRow;
        }
        string action;
        float progress;
        if (dead) { action = "Dying"; progress = (Time.unscaledTime - deathAt) / 0.85f; }
        else if (ai && (ai.CurrentState == EnemyAIState.Telegraph || ai.CurrentState == EnemyAIState.SlamTelegraph))
        {
            action = "Attacking";
            progress = Mathf.Min(0.42f, (now - strikeStart) * 1.4f);
        }
        else if (now < strikeEnd)
        {
            action = "Attacking";
            progress = now < strikeAt
                ? 0.45f * Mathf.InverseLerp(strikeStart, strikeAt, now)
                : Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(strikeAt, strikeEnd, now));
        }
        else if (now < hitUntil) { action = "TakingDamage"; progress = 1f - (hitUntil - now) / 0.22f; }
        else
        {
            if (walking != moving) cycle = 0;
            moving = walking;
            action = walking ? "Walking" : "Staying";
            cycle = Mathf.Repeat(cycle + Time.deltaTime * (walking ? 1.6f : 0.85f), 1f);
            progress = cycle;
        }
        var frames = Clip(action);
        int count = frames.GetLength(1);
        display.sprite = frames[dir, Mathf.Clamp(Mathf.FloorToInt(progress * count), 0, count - 1)];
    }

    Sprite[,] Clip(string action)
    {
        string key = skin + "/" + action;
        if (clips.TryGetValue(key, out var frames) && frames[0,0]) return frames;
        Texture2D texture = Resources.Load<Texture2D>("LpcFighters/" + key);
        int count = texture.width / Cell;
        frames = new Sprite[4, count];
        for (int dir = 0; dir < 4; dir++)
        for (int i = 0; i < count; i++)
        {
            var rect = new Rect(i * Cell, (3 - dir) * Cell, Cell, Cell);
            frames[dir,i] = Sprite.Create(texture, rect, new Vector2(0.5f, 36f / Cell),
                PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        clips[key] = frames;
        return frames;
    }
}
