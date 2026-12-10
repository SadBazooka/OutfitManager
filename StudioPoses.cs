using System;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace OutfitPresets
{
    internal sealed partial class StudioView
    {
        private const int ArmedPose = 3;
        private const int InspectWeapon = 6, HoldSignal = 7;
        internal static readonly string[] PoseNames = { "Idle", "Lookout", "Alert", "Weapon in hands", "Glance around", "Check hand", "Inspect weapon", "Hold signal" };
        private static readonly string[] PoseStates =
            { "GUI.GUI_IDLE", "GUI.LookOut", "GUI.LookOut_Alert", null, "GUI.LookOut_Subtle", "GUI.WeaponCheck_Melee" };

        internal int PoseIndex { get; private set; }
        internal string PoseName => PoseNames[PoseIndex];
        internal Action ReloadForPose { get; set; }
        private Animator poseAnimator;
        private int poseLayer, poseState;
        private bool repeatWeaponAction;
        private float nextWeaponAction;
        private static bool UsesWeapon(int index) => index == ArmedPose || index == InspectWeapon || index == HoldSignal;

        internal void SetPose(int index)
        {
            if (index < 0 || index >= PoseNames.Length || index == PoseIndex) return;
            bool reload = UsesWeapon(index) || UsesWeapon(PoseIndex);
            repeatWeaponAction=false;
            PoseIndex = index;
            if (reload) ReloadForPose?.Invoke();
            else if (model != null) ApplyPose();
        }

        private static bool AddPreviewWeapon(PlayerVisualRepresentation visual, InventoryEquipment equipment)
        {
            var gun = PlayerModelLoader.GetItemInHands(visual, null) as Weapon;
            if (gun == null) return false;
            if (ReferenceEquals(visual.Equipment, equipment))
                throw new InvalidOperationException("Studio equipment must be a detached preview.");

            // The loader selects the first occupied firearm slot on its own visual representation.
            foreach (var slot in new[] { EquipmentSlot.FirstPrimaryWeapon, EquipmentSlot.SecondPrimaryWeapon, EquipmentSlot.Holster })
            {
                if (visual.Equipment.GetSlot(slot).ContainedItem != gun) continue;
                var copy = gun.CloneItem();
                var destination = equipment.GetSlot(slot);
                destination.AddWithoutRestrictions(copy);
                if (destination.ContainedItem != copy)
                    throw new InvalidOperationException("Could not attach the firearm to the preview.");
                return true;
            }
            return false;
        }

        private float CapturePoseTime()
        {
            if (UsesWeapon(PoseIndex) || !poseAnimator || poseLayer < 0) return 0f;
            var state = poseAnimator.GetCurrentAnimatorStateInfo(poseLayer);
            return state.fullPathHash == Animator.StringToHash(PoseStates[PoseIndex])
                ? Mathf.Repeat(state.normalizedTime, 1f) : 0f;
        }

        private void ApplyPose() => ApplyPoseAt(0f);

        private void ApplyPoseAt(float normalizedTime)
        {
            // The native loader drives the firearm-specific stance, grip and weapon animator.
            repeatWeaponAction=false;
            if (UsesWeapon(PoseIndex))
            {
                if(PoseIndex!=ArmedPose) StartWeaponAction();
                return;
            }
            poseAnimator = model.ModelPlayerPoser.GetComponent<Animator>();
            poseLayer = poseAnimator.GetLayerIndex("GUI");
            poseState = Animator.StringToHash(PoseStates[PoseIndex]);
            if (poseLayer < 0 || !poseAnimator.HasState(poseLayer, poseState))
            {
                poseAnimator = null;
                Status?.Invoke("This PMC animator does not contain the " + PoseName + " pose.");
                return;
            }
            poseAnimator.SetLayerWeight(poseLayer, 1f);
            poseAnimator.speed = 1f;
            poseAnimator.Play(poseState, poseLayer, normalizedTime);
            poseAnimator.Update(0f);
        }

        static readonly AccessTools.FieldRef<MenuPlayerPoser, IAnimator> WeaponAnimator =
            AccessTools.FieldRefAccess<MenuPlayerPoser,IAnimator>("_weaponAnimator");
        static readonly AccessTools.FieldRef<MenuPlayerPoser, int> WeaponOperation =
            AccessTools.FieldRefAccess<MenuPlayerPoser,int>("_weaponAnimationType");
        static readonly AccessTools.FieldRef<MenuPlayerPoser, EInteraction> WeaponGesture =
            AccessTools.FieldRefAccess<MenuPlayerPoser,EInteraction>("_gestureAnimationType");

        private void StartWeaponAction()
        {
            var poser=model.ModelPlayerPoser;
            var weapon=WeaponAnimator(poser);
            if(weapon==null) return;
            bool inspect=PoseIndex==InspectWeapon;
            int trigger=inspect ? AnimationControllerParametersTable.TRIGGER_LOOK : AnimationControllerParametersTable.TRIGGER_GESTURE;
            if(!weapon.HasParameter(trigger))
            {
                Status?.Invoke("This weapon does not support this animation.");
                return;
            }
            // ChangeWeapon registers Inspect first. The native body animation event triggers
            // this operation or gesture once the hands and weapon are in position.
            WeaponOperation(poser)=inspect ? 0 : -1;
            WeaponGesture(poser)=inspect ? EInteraction.None : EInteraction.HoldGesture;
            poser.TurnOffLights();
            repeatWeaponAction=true;
            nextWeaponAction=Time.time+5f;
        }

        private void Update()
        {
            if (model == null || IsLoading) return;
            if (UsesWeapon(PoseIndex))
            {
                if(repeatWeaponAction && Time.time>=nextWeaponAction &&
                    !model.ModelPlayerPoser.PlayerAnimatorController.GetBool(PlayerAnimator.UI_WEAPON_OPERATION))
                    StartWeaponAction();
                return;
            }
            if (PoseIndex == 0 || !poseAnimator) return;
            // EFT's unarmed menu actions return to idle after a single playthrough.
            var state = poseAnimator.GetCurrentAnimatorStateInfo(poseLayer);
            if (!poseAnimator.IsInTransition(poseLayer) && (state.fullPathHash != poseState ||
                (!state.loop && state.normalizedTime >= 1f)))
                poseAnimator.Play(poseState, poseLayer, 0f);
        }
    }
}
