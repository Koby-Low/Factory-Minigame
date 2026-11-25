using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Put this on the character model (the object with the Animator).
// It shrinks the head bone every frame after the animation has played,
// so the first-person camera no longer sees the inside of the head.
//
// The shadow keeps its head: every mesh that uses the head (body, hat, ...) gets an invisible
// "shadow only" copy that follows a full-size copy of the head bones. The real meshes stop
// casting shadows, the copies cast them instead, so the shadow looks like the whole character.
public class HideHeadFirstPerson : MonoBehaviour
{
    [Tooltip("The character's head bone. Leave empty on a Humanoid rig to find it automatically.")]
    [SerializeField] private Transform headBone;

    [Tooltip("Turn off to show the head again, e.g. for a third-person cutscene.")]
    [SerializeField] private bool hideHead = true;

    [Tooltip("Keep the head (and hat) in the character's shadow while it is hidden from the camera.")]
    [SerializeField] private bool keepHeadInShadow = true;

    private Vector3 originalScale;

    // Full-size copies of the head bone and its children (original -> copy)
    private readonly List<Transform> originalBones = new List<Transform>();
    private readonly List<Transform> shadowBones = new List<Transform>();

    // The real meshes and their shadow-only copies
    private readonly List<SkinnedMeshRenderer> realRenderers = new List<SkinnedMeshRenderer>();
    private readonly List<SkinnedMeshRenderer> shadowRenderers = new List<SkinnedMeshRenderer>();
    private readonly List<ShadowCastingMode> originalShadowModes = new List<ShadowCastingMode>();

    void Awake()
    {
        if (headBone == null)
        {
            Animator animator = GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            }
        }

        if (headBone == null)
        {
            Debug.LogWarning("HideHeadFirstPerson: no head bone assigned.", this);
            enabled = false;
            return;
        }

        originalScale = headBone.localScale;

        if (keepHeadInShadow)
        {
            CreateShadowCopies();
        }
    }

    // LateUpdate runs after the Animator, so the animation can't undo this
    void LateUpdate()
    {
        headBone.localScale = hideHead ? Vector3.one * 0.001f : originalScale;

        bool useShadowCopies = hideHead && keepHeadInShadow;

        // Real meshes cast the shadow when the head is visible, the copies when it's hidden
        for (int i = 0; i < realRenderers.Count; i++)
        {
            if (realRenderers[i] == null || shadowRenderers[i] == null) continue;

            realRenderers[i].shadowCastingMode = useShadowCopies ? ShadowCastingMode.Off : originalShadowModes[i];
            shadowRenderers[i].enabled = useShadowCopies && realRenderers[i].enabled;

            // Follow facial expressions etc., if the mesh has blend shapes
            int blendShapes = realRenderers[i].sharedMesh != null ? realRenderers[i].sharedMesh.blendShapeCount : 0;
            for (int b = 0; b < blendShapes; b++)
            {
                shadowRenderers[i].SetBlendShapeWeight(b, realRenderers[i].GetBlendShapeWeight(b));
            }
        }

        if (useShadowCopies)
        {
            // Copy the animated pose onto the full-size head bones
            for (int i = 0; i < originalBones.Count; i++)
            {
                Transform original = originalBones[i];
                Transform copy = shadowBones[i];
                copy.localPosition = original.localPosition;
                copy.localRotation = original.localRotation;
                copy.localScale = original == headBone ? originalScale : original.localScale;
            }
        }
    }

    void OnDisable()
    {
        // Give the real meshes their shadows back
        for (int i = 0; i < realRenderers.Count; i++)
        {
            if (realRenderers[i] != null) realRenderers[i].shadowCastingMode = originalShadowModes[i];
            if (shadowRenderers[i] != null) shadowRenderers[i].enabled = false;
        }

        if (headBone != null) headBone.localScale = originalScale;
    }

    private void CreateShadowCopies()
    {
        // 1. Full-size copy of the head bone and everything under it
        Dictionary<Transform, Transform> boneMap = new Dictionary<Transform, Transform>();
        CopyBone(headBone, headBone.parent, boneMap);

        // 2. A shadow-only copy of every mesh that is bent by one of those bones
        foreach (SkinnedMeshRenderer real in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Transform[] bones = real.bones;
            bool usesHead = false;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && boneMap.TryGetValue(bones[i], out Transform copyBone))
                {
                    bones[i] = copyBone;
                    usesHead = true;
                }
            }

            if (!usesHead)
                continue;

            GameObject go = new GameObject(real.name + " (Head Shadow)");
            go.layer = real.gameObject.layer;
            go.transform.SetParent(real.transform.parent, false);
            go.transform.localPosition = real.transform.localPosition;
            go.transform.localRotation = real.transform.localRotation;
            go.transform.localScale = real.transform.localScale;

            SkinnedMeshRenderer shadow = go.AddComponent<SkinnedMeshRenderer>();
            shadow.sharedMesh = real.sharedMesh;
            shadow.sharedMaterials = real.sharedMaterials;
            shadow.bones = bones;
            shadow.rootBone = real.rootBone != null && boneMap.TryGetValue(real.rootBone, out Transform root) ? root : real.rootBone;
            shadow.localBounds = real.localBounds;
            shadow.updateWhenOffscreen = real.updateWhenOffscreen;
            shadow.quality = real.quality;
            shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;   // invisible to the camera, only casts a shadow
            shadow.receiveShadows = false;

            realRenderers.Add(real);
            shadowRenderers.Add(shadow);
            originalShadowModes.Add(real.shadowCastingMode);
        }
    }

    private void CopyBone(Transform original, Transform parent, Dictionary<Transform, Transform> boneMap)
    {
        Transform copy = new GameObject(original.name + " (Shadow)").transform;
        copy.SetParent(parent, false);
        copy.localPosition = original.localPosition;
        copy.localRotation = original.localRotation;
        copy.localScale = original == headBone ? originalScale : original.localScale;

        boneMap[original] = copy;
        originalBones.Add(original);
        shadowBones.Add(copy);

        // Copy the children first into a list: the copy itself is added under the same parent
        List<Transform> children = new List<Transform>();
        foreach (Transform child in original) children.Add(child);
        foreach (Transform child in children) CopyBone(child, copy, boneMap);
    }
}
