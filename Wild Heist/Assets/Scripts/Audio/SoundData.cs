using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
    public class SoundData
    {
        public string name;
        public AudioClip clip;
        public List<AudioClip> clips = new List<AudioClip>();

        [Header("Playback Settings")]
        public bool loop = false;
        public bool playOnAwake = false;
        [Range(0, 256)] public int priority = 128;
        [Range(0f, 1f)] public float defaultVolume = 1f;
        [Range(0.5f, 1.5f)] public float defaultPitch = 1f;
        [Range(0f, 1f)] public float spatialBlend = 0f;

        [Header("3D Settings")]
        [Min(0.1f)] public float minDistance = 1f;
        [Min(0.5f)] public float maxDistance = 25f;

        [Header("Variation")]
        public bool randomizePitchOnSingleClip = true;
        [Range(0f, 0.3f)] public float pitchVariation = 0.15f;

        public bool IsSingleClip()
        {
            int validClipsCount = 0;
            if (clips != null)
            {
                for (int i = 0; i < clips.Count; i++)
                {
                    if (clips[i] != null)
                        validClipsCount++;
                }
            }

            if (validClipsCount > 0)
                return validClipsCount == 1;

            return clip != null;
        }
    }