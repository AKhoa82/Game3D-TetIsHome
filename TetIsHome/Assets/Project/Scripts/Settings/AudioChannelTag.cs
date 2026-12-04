using UnityEngine;

/// <summary>
/// Gan len GameObject co AudioSource de chon thanh am luong trong Cai dat dieu khien no.
/// AudioSource khong gan component nay duoc tinh la Hieu ung am thanh.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AudioChannelTag : MonoBehaviour
{
    [SerializeField] private AudioChannel channel = AudioChannel.Music;
    [Tooltip("Bat = script khac tu chinh am luong nguon nay (vd nhac menu), GameSettings khong dong vao")]
    [SerializeField] private bool ignoreSettings;

    public AudioChannel Channel => channel;
    public bool IgnoreSettings => ignoreSettings;

    public void Configure(AudioChannel newChannel, bool ignore)
    {
        channel = newChannel;
        ignoreSettings = ignore;
    }
}
