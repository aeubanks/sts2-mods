using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using Packmaster.Character;

namespace Downfall.Core;

public enum DownfallIdleStyle
{
    Grounded,
    Floating,
    FloatingMystical
}

/// <summary>
/// Drives subtle idle motion plus Attack/Cast/Hit/Death and character-specific transition
/// animations for Sprite2D-based Downfall characters (which have no Spine animator).
/// Attached as a child of the character's Sprite2D so it is freed automatically with the sprite.
/// </summary>
public sealed partial class DownfallSpriteAnimator : Node
{
    public const string AnimatorNodeName = "DownfallSpriteAnimator";

    private Sprite2D? _sprite;
    private Creature? _creature;
    private Vector2 _basePosition;
    private Vector2 _baseScale = Vector2.One;
    private DownfallIdleStyle _idleStyle = DownfallIdleStyle.Grounded;
    private Tween? _actionTween;
    private float _idleTime;
    private bool _isDead;

    private float FacingSign =>
        _creature?.GetPower<SurroundedPower>()?.Facing == SurroundedPower.Direction.Left ? -1f : 1f;

    private Vector2 SignedBaseScale => new(_baseScale.X * FacingSign, _baseScale.Y);

    public static DownfallSpriteAnimator? ForCreature(Creature? creature)
    {
        if (creature is null)
            return null;

        var body = NCombatRoom.Instance?.GetCreatureNode(creature)?.Visuals?.Body as Sprite2D;
        return body?.GetNodeOrNull<DownfallSpriteAnimator>(AnimatorNodeName);
    }

    internal static DownfallSpriteAnimator? Attach(Sprite2D sprite, DownfallIdleStyle idleStyle, Creature? creature = null, bool allowInNonInteractive = false)
    {
        if ((!allowInNonInteractive && NonInteractiveMode.IsActive) || !GodotObject.IsInstanceValid(sprite))
            return null;

        var existing = sprite.GetNodeOrNull<DownfallSpriteAnimator>(AnimatorNodeName);
        if (existing is not null)
        {
            if (creature is not null)
                existing._creature = creature;
            existing.SyncFacing();
            return existing;
        }

        var animator = new DownfallSpriteAnimator
        {
            Name = AnimatorNodeName,
            _sprite = sprite,
            _creature = creature,
            _basePosition = sprite.Position,
            _baseScale = new Vector2(Mathf.Abs(sprite.Scale.X), sprite.Scale.Y),
            _idleStyle = idleStyle
        };
        sprite.AddChild(animator);
        animator.SyncFacing();
        return animator;
    }

    public void SyncFacing()
    {
        if (_sprite is null || !GodotObject.IsInstanceValid(_sprite))
            return;

        if (_actionTween is not null && GodotObject.IsInstanceValid(_actionTween) && _actionTween.IsRunning())
        {
            KillActionTween();
            if (!_isDead)
            {
                _sprite.Position = _basePosition;
                _sprite.Rotation = 0f;
                _sprite.Modulate = Colors.White;
            }
        }

        _sprite.Scale = SignedBaseScale;
    }

    public override void _ExitTree()
    {
        KillActionTween();
        base._ExitTree();
    }

    public override void _Process(double delta)
    {
        if (_isDead || _sprite is null || !GodotObject.IsInstanceValid(_sprite))
            return;

        if (_actionTween is not null && GodotObject.IsInstanceValid(_actionTween) && _actionTween.IsRunning())
            return;

        _idleTime += (float)delta;

        var baseScale = SignedBaseScale;
        switch (_idleStyle)
        {
            case DownfallIdleStyle.Floating:
            {
                float wave = Mathf.Sin(_idleTime * 2.1f);
                _sprite.Position = _basePosition + new Vector2(0f, wave * 7f);
                _sprite.Scale = baseScale;
                _sprite.Rotation = 0f;
                break;
            }
            case DownfallIdleStyle.FloatingMystical:
            {
                float wave = Mathf.Sin(_idleTime * 2.2f);
                float sway = Mathf.Sin(_idleTime * 1.35f);
                float pulse = 1f + Mathf.Sin(_idleTime * 2.8f) * 0.024f;
                _sprite.Position = _basePosition + new Vector2(0f, wave * 8f);
                _sprite.Scale = baseScale * pulse;
                _sprite.Rotation = sway * 0.045f;
                break;
            }
            default:
            {
                // Subtle breathing squash-and-stretch with slight Y compensation so feet stay grounded.
                float breath = Mathf.Sin(_idleTime * 2.3f);
                _sprite.Scale = new Vector2(
                    baseScale.X * (1f + breath * 0.016f),
                    baseScale.Y * (1f - breath * 0.020f));
                _sprite.Position = _basePosition + new Vector2(0f, breath * 3.0f);
                _sprite.Rotation = 0f;
                break;
            }
        }
    }

    public bool IsActionRunning =>
        _actionTween is not null && GodotObject.IsInstanceValid(_actionTween) && _actionTween.IsRunning();

    public bool IsDead => _isDead;

    public void PlayTrigger(string trigger)
    {
        if (NonInteractiveMode.IsActive || _sprite is null || !GodotObject.IsInstanceValid(_sprite) || !_sprite.IsInsideTree())
            return;

        if (string.Equals(trigger, "Dead", StringComparison.OrdinalIgnoreCase))
        {
            PlayDeath();
            return;
        }

        if (string.Equals(trigger, "Revive", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trigger, "Idle", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trigger, "Relaxed", StringComparison.OrdinalIgnoreCase))
        {
            RestoreIdle();
            return;
        }

        if (_isDead)
            return;

        if (trigger.Contains("Hit", StringComparison.OrdinalIgnoreCase))
        {
            PlayHit();
        }
        else if (trigger.Contains("Cast", StringComparison.OrdinalIgnoreCase))
        {
            PlayCast();
        }
        else if (trigger.Contains("Attack", StringComparison.OrdinalIgnoreCase)
            || trigger.Contains("Slash", StringComparison.OrdinalIgnoreCase)
            || trigger.Contains("Strike", StringComparison.OrdinalIgnoreCase))
        {
            PlayAttack();
        }
    }

    public void PlayAttack()
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        float dir = FacingSign;
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        // Wind-up pull-back
        tween.SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition + new Vector2(-10f * dir, 3f), 0.04 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 1.06f, baseScale.Y * 0.94f), 0.04 * speed);
        tween.TweenProperty(sprite, "rotation", -0.04f * dir, 0.04 * speed);

        // Forward attack lunge
        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition + new Vector2(54f * dir, -8f), 0.11 * speed)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 1.09f, baseScale.Y * 0.95f), 0.11 * speed)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", 0.09f * dir, 0.11 * speed)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);

        // Return smoothly
        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition, 0.17 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", baseScale, 0.17 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", 0f, 0.17 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    public void PlayCast(bool onlyIfIdle = false)
    {
        if (onlyIfIdle && IsActionRunning)
            return;
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        // Upward hop & subtle luminous cast pulse
        tween.SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition + new Vector2(0f, -18f), 0.11 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 0.95f, baseScale.Y * 1.07f), 0.11 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", new Color(1.26f, 1.26f, 1.22f, 1f), 0.09 * speed);

        // Settle back
        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition, 0.16 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", baseScale, 0.16 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", Colors.White, 0.16 * speed);
    }

    public void PlayHit()
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        float dir = FacingSign;
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        // Knockback & red-white recoil flash
        tween.SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition + new Vector2(-26f * dir, -4f), 0.06 * speed)
            .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", -0.08f * dir, 0.06 * speed);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 0.92f, baseScale.Y * 1.06f), 0.06 * speed);
        tween.TweenProperty(sprite, "modulate", new Color(1.55f, 0.72f, 0.72f, 1f), 0.05 * speed);

        // Quick counter-shake
        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition + new Vector2(8f * dir, 0f), 0.08 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(sprite, "rotation", 0.03f * dir, 0.08 * speed);

        // Settle
        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition, 0.12 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", 0f, 0.12 * speed);
        tween.TweenProperty(sprite, "scale", baseScale, 0.12 * speed);
        tween.TweenProperty(sprite, "modulate", Colors.White, 0.12 * speed);
    }

    public void PlayGuardianModeShift(bool defensive)
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        float dir = FacingSign;
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        // Start from a curled/rotated burst so the synchronous texture swap animates seamlessly.
        sprite.Scale = defensive
            ? new Vector2(baseScale.X * 1.25f, baseScale.Y * 0.68f)
            : new Vector2(baseScale.X * 0.74f, baseScale.Y * 1.22f);
        sprite.Rotation = (defensive ? -0.45f : 0.35f) * dir;
        sprite.Position = _basePosition + new Vector2(0f, defensive ? 12f : -16f);
        sprite.Modulate = defensive
            ? new Color(0.95f, 1.35f, 1.55f, 1f)
            : new Color(1.45f, 1.30f, 0.90f, 1f);

        tween.SetParallel(true);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 1.08f, baseScale.Y * 0.94f), 0.18 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", 0f, 0.22 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "position", _basePosition, 0.20 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", Colors.White, 0.24 * speed);

        tween.Chain();
        tween.TweenProperty(sprite, "scale", baseScale, 0.08 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    public void PlayChampStanceTransition(Color auraColor)
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        sprite.Scale = new Vector2(baseScale.X * 0.88f, baseScale.Y * 1.14f);
        sprite.Position = _basePosition + new Vector2(0f, -14f);
        sprite.Modulate = auraColor;

        tween.SetParallel(true);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 1.10f, baseScale.Y * 0.93f), 0.14 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "position", _basePosition, 0.16 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", Colors.White, 0.24 * speed);

        tween.Chain();
        tween.TweenProperty(sprite, "scale", baseScale, 0.08 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }

    public void PlayGremlinSwap(bool isNobTransform)
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        float dir = FacingSign;
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        if (isNobTransform)
        {
            sprite.Scale = baseScale * 0.55f;
            sprite.Position = _basePosition + new Vector2(0f, -24f);
            sprite.Modulate = new Color(1.60f, 0.72f, 0.72f, 1f);

            tween.SetParallel(true);
            tween.TweenProperty(sprite, "scale", baseScale * 1.22f, 0.16 * speed)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(sprite, "position", _basePosition, 0.18 * speed)
                .SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(sprite, "modulate", Colors.White, 0.28 * speed);

            tween.Chain();
            tween.TweenProperty(sprite, "scale", baseScale, 0.10 * speed)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            return;
        }

        // Crisp tag-in hop bounce from behind
        sprite.Position = _basePosition + new Vector2(-28f * dir, -24f);
        sprite.Scale = new Vector2(baseScale.X * 0.88f, baseScale.Y * 1.14f);
        sprite.Rotation = 0.08f * dir;

        tween.SetParallel(true);
        tween.TweenProperty(sprite, "position", _basePosition, 0.15 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "rotation", 0f, 0.15 * speed);
        tween.TweenProperty(sprite, "scale", new Vector2(baseScale.X * 1.16f, baseScale.Y * 0.85f), 0.15 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        tween.Chain();
        tween.TweenProperty(sprite, "scale", baseScale, 0.09 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public void PlayHexaPulse(Color flashColor, float spinRad = 0.22f)
    {
        if (!CanPlayAction(out var sprite))
            return;

        float speed = GetSpeedScale();
        var baseScale = SignedBaseScale;
        var tween = BeginActionTween(sprite);

        tween.SetParallel(true);
        tween.TweenProperty(sprite, "rotation", spinRad, 0.12 * speed)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", baseScale * 1.11f, 0.10 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", flashColor, 0.09 * speed);

        tween.Chain().SetParallel(true);
        tween.TweenProperty(sprite, "rotation", 0f, 0.18 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "scale", baseScale, 0.18 * speed)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(sprite, "modulate", Colors.White, 0.18 * speed);
    }

    public void PlayDeath(bool immediate = false)
    {
        if (_sprite is null || !GodotObject.IsInstanceValid(_sprite))
            return;

        _isDead = true;
        float dir = FacingSign;
        var deadPos = _basePosition + new Vector2(-22f * dir, 42f);
        var deadModulate = new Color(0.45f, 0.45f, 0.45f, 0.78f);
        float deadRotation = -1.25f * dir;

        if (immediate || !_sprite.IsInsideTree() || NonInteractiveMode.IsActive)
        {
            KillActionTween();
            _sprite.Scale = SignedBaseScale;
            _sprite.Rotation = deadRotation;
            _sprite.Position = deadPos;
            _sprite.Modulate = deadModulate;
            return;
        }

        float speed = GetSpeedScale();
        var tween = BeginActionTween(_sprite);

        tween.SetParallel(true);
        tween.TweenProperty(_sprite, "rotation", deadRotation, 0.45 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_sprite, "position", deadPos, 0.45 * speed)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_sprite, "modulate", deadModulate, 0.45 * speed);
    }

    private void RestoreIdle()
    {
        _isDead = false;
        KillActionTween();
        if (_sprite is not null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Position = _basePosition;
            _sprite.Scale = SignedBaseScale;
            _sprite.Rotation = 0f;
            _sprite.Modulate = Colors.White;
        }
    }

    private bool CanPlayAction(out Sprite2D sprite)
    {
        if (NonInteractiveMode.IsActive || _isDead || _sprite is null || !GodotObject.IsInstanceValid(_sprite) || !_sprite.IsInsideTree())
        {
            sprite = null!;
            return false;
        }
        sprite = _sprite;
        return true;
    }

    private Tween BeginActionTween(Sprite2D sprite)
    {
        KillActionTween();
        sprite.Position = _basePosition;
        sprite.Scale = SignedBaseScale;
        sprite.Rotation = 0f;
        sprite.Modulate = Colors.White;
        _actionTween = sprite.CreateTween();
        return _actionTween;
    }

    private void KillActionTween()
    {
        if (_actionTween is not null && GodotObject.IsInstanceValid(_actionTween) && _actionTween.IsRunning())
            _actionTween.Kill();
        _actionTween = null;
    }

    private static float GetSpeedScale() =>
        SaveManager.Instance?.PrefsSave.FastMode == FastModeType.Fast ? 0.65f : 1.0f;
}

internal static class DownfallSpriteAnimatorHelper
{
    public static bool TryGetIdleStyle(CharacterModel? character, out DownfallIdleStyle idleStyle)
    {
        if (character is DownfallCharacter downfall)
        {
            idleStyle = downfall.IdleStyle;
            return true;
        }
        if (character is ThePackmaster)
        {
            idleStyle = DownfallIdleStyle.Grounded;
            return true;
        }
        idleStyle = DownfallIdleStyle.Grounded;
        return false;
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature._Ready))]
internal static class DownfallCreatureAnimatorAttachPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance)
    {
        if (!DownfallSpriteAnimatorHelper.TryGetIdleStyle(__instance.Entity?.Player?.Character, out var idleStyle))
            return;

        if (__instance.Visuals?.Body is Sprite2D sprite)
        {
            var animator = DownfallSpriteAnimator.Attach(sprite, idleStyle, __instance.Entity);
            if (__instance.Entity?.IsDead == true)
            {
                animator?.PlayDeath(immediate: true);
            }
        }
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class DownfallCreatureSetAnimTriggerPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance, string trigger)
    {
        if (!DownfallSpriteAnimatorHelper.TryGetIdleStyle(__instance.Entity?.Player?.Character, out var idleStyle))
            return;

        if (__instance.Visuals?.Body is Sprite2D sprite)
        {
            var animator = sprite.GetNodeOrNull<DownfallSpriteAnimator>(DownfallSpriteAnimator.AnimatorNodeName)
                ?? DownfallSpriteAnimator.Attach(sprite, idleStyle, __instance.Entity);
            animator?.PlayTrigger(trigger);
        }
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
internal static class DownfallCreatureDeathAnimPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance, ref float __result)
    {
        if (!DownfallSpriteAnimatorHelper.TryGetIdleStyle(__instance.Entity?.Player?.Character, out var idleStyle))
            return;

        if (__instance.Entity?.Player is { } player && !NonInteractiveMode.IsActive)
        {
            SfxCmd.PlayDeath(player);
            __instance.Visuals?.RemoveFormVfx();
        }

        if (__instance.Visuals?.Body is Sprite2D sprite)
        {
            var animator = sprite.GetNodeOrNull<DownfallSpriteAnimator>(DownfallSpriteAnimator.AnimatorNodeName)
                ?? DownfallSpriteAnimator.Attach(sprite, idleStyle, __instance.Entity);
            animator?.PlayTrigger("Dead");
        }

        __result = Math.Max(__result, 0.55f);
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartReviveAnim))]
internal static class DownfallCreatureReviveAnimPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCreature __instance)
    {
        if (!DownfallSpriteAnimatorHelper.TryGetIdleStyle(__instance.Entity?.Player?.Character, out _))
            return;

        if (__instance.Visuals?.Body is Sprite2D sprite)
        {
            sprite.GetNodeOrNull<DownfallSpriteAnimator>(DownfallSpriteAnimator.AnimatorNodeName)?.PlayTrigger("Revive");
        }
    }
}

[HarmonyPatch(typeof(SurroundedPower), "FaceDirection")]
internal static class DownfallSurroundedFacingPatch
{
    [HarmonyPostfix]
    private static void Postfix(SurroundedPower __instance)
    {
        DownfallSpriteAnimator.ForCreature(__instance.Owner)?.SyncFacing();
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
internal static class DownfallSkillCastAnimPatch
{
    [HarmonyPostfix]
    private static void Postfix(CardPlay cardPlay)
    {
        if (NonInteractiveMode.IsActive)
            return;

        var card = cardPlay.Card;
        if (card.Type is not (CardType.Skill or CardType.Power))
            return;

        if (!DownfallSpriteAnimatorHelper.TryGetIdleStyle(card.Owner?.Character, out _))
            return;

        DownfallSpriteAnimator.ForCreature(card.Owner!.Creature)?.PlayCast(onlyIfIdle: true);
    }
}
