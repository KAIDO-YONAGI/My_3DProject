using UnityEngine;

namespace Core.Scripts.Audio
{
    /// <summary>保存一个音频片段、同类片段中的随机选取权重与片段自身的播放音量。</summary>
    [System.Serializable]
    public struct AudioItem
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float weight;

        [Tooltip("片段自身的播放音量；实际音量 = 该值 × AudioPlayerManager 的总音量。")]
        [Range(0f, 1f)]
        public float volume;
    }

    /// <summary>按音效类型组织音频片段，并指定同类型多片段的选取方式。</summary>
    [System.Serializable]
    public class SFXEntry
    {
        public AudioType type;
        public AudioItem[] items;

        [Tooltip("同类型多片段的选取方式：Random 按权重随机，Sequential 按数组顺序循环。")]
        public SFXPlaybackMode playbackMode;
    }

    /// <summary>按背景音乐类型组织可随机播放的音频片段。</summary>
    [System.Serializable]
    public class BGMEntry
    {
        public BGMType type;
        public AudioItem[] items;
    }

    /// <summary>
    /// 音频配置表：音效与背景音乐按枚举登记。音效按条目的选取方式取片段，
    /// 随机模式按权重选取，权重全为零时取第一条；顺序模式按数组顺序循环。
    /// 每个片段自带局部音量，与播放器的总音量相乘后才是实际音量。
    /// </summary>
    [CreateAssetMenu(fileName = "AudioConfig", menuName = "Audio/AudioConfig", order = 0)]
    public class AudioConfigSO : ScriptableObject
    {
        public SFXEntry[] sfxEntries;
        public BGMEntry[] bgmEntries;

        /// <summary>
        /// 按音效类型取一条片段及其局部音量，未登记该类型时返回空条目。
        /// 顺序模式使用调用方给出的序列号循环取片段，随机模式忽略序列号。
        /// </summary>
        /// <param name="type">配置表中登记的音效类型。</param>
        /// <param name="sequenceIndex">同一类型的累计播放序号，必须为非负整数。</param>
        public AudioItem GetSFXItem(AudioType type, int sequenceIndex)
        {
            foreach (var entry in sfxEntries)
            {
                if (entry.type != type || entry.items == null || entry.items.Length <= 0)
                    continue;

                if (entry.playbackMode == SFXPlaybackMode.Sequential)
                {
                    return entry.items[sequenceIndex % entry.items.Length];
                }

                return PickWeighted(entry.items);
            }

            return default;
        }

        /// <summary>按背景音乐类型取一条片段及其局部音量，未登记该类型时返回空条目。</summary>
        public AudioItem GetBGMItem(BGMType type)
        {
            foreach (var entry in bgmEntries)
            {
                if (entry.type == type && entry.items != null && entry.items.Length > 0)
                {
                    return PickWeighted(entry.items);
                }
            }

            return default;
        }

        /// <summary>
        /// 按类型与正在播放的片段读取局部音量，供运行中重新读取配置；
        /// 片段未登记在该类型下时返回 1，保证音量不会被配置错误清零。
        /// </summary>
        public float GetBGMItemVolume(BGMType type, AudioClip clip)
        {
            foreach (var entry in bgmEntries)
            {
                if (entry.type != type || entry.items == null)
                    continue;

                foreach (var item in entry.items)
                {
                    if (item.clip == clip)
                    {
                        return item.volume;
                    }
                }
            }

            return 1f;
        }

        /// <summary>按音效类型取一条片段，未登记该类型时返回空。</summary>
        public AudioClip GetSFXClip(AudioType type, int sequenceIndex)
        {
            return GetSFXItem(type, sequenceIndex).clip;
        }

        /// <summary>按背景音乐类型取一条片段，未登记该类型时返回空。</summary>
        public AudioClip GetBGMClip(BGMType type)
        {
            return GetBGMItem(type).clip;
        }

        private AudioItem PickWeighted(AudioItem[] items)
        {
            float total = 0f;
            foreach (var item in items) total += item.weight;
            float r = Random.Range(0f, total);
            foreach (var item in items)
            {
                r -= item.weight;
                if (r <= 0f) return item;
            }
            return items[items.Length - 1];
        }
    }
}
