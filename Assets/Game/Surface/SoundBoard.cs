using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Neon.Rhythm;

namespace Neon.Surface
{
    public sealed class SoundBoard
    {
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly AudioSource[] channels=new AudioSource[16];
        readonly AudioSource city;
        readonly RhythmPlayer clock;
        int cursor;
        public float Level { get; private set; }
        public AudioClip Theme=>clips["Skyline"];

        public SoundBoard(RhythmPlayer music)
        {
            clock=music;
            var mixer=Resources.Load<AudioMixer>("SurfaceMix");
            AudioMixerGroup bus=mixer?mixer.FindMatchingGroups("Master")[0]:null;
            music.GetComponent<AudioSource>().outputAudioMixerGroup=bus;
            foreach(var clip in Resources.LoadAll<AudioClip>("Sound")) clips[clip.name]=clip;
            foreach(var clip in clips.Values) if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
            var go=new GameObject("Street audio");
            go.transform.SetParent(music.transform,false);
            for(int i=0;i<channels.Length;i++)
            {
                var channel=channels[i]=go.AddComponent<AudioSource>();
                channel.outputAudioMixerGroup=bus;
                channel.playOnAwake=false;
            }
            city=go.AddComponent<AudioSource>();
            city.outputAudioMixerGroup=bus;
            city.clip=clips["City"];
            city.loop=true;
            SetLevels(PlayerPrefs.GetFloat("Surface.music",.59f),PlayerPrefs.GetFloat("Surface.sfx",.68f));
            city.Play();
        }

        public void SetLevels(float music,float sfx)
        {
            Level=sfx;
            clock.volume=music;
            city.volume=.075f*sfx;
            PlayerPrefs.SetFloat("Surface.music",music);
            PlayerPrefs.SetFloat("Surface.sfx",sfx);
        }

        public void Play(string name,float x=240,float gain=.5f)
        {
            if(!clips.TryGetValue(name,out var clip))return;
            var channel=channels[cursor++%channels.Length];
            channel.clip=clip;
            channel.pitch=Random.Range(.92f,1.08f);
            channel.panStereo=Mathf.Clamp((x-180)/420,-.68f,.68f);
            channel.volume=gain*Level;
            channel.Play();
        }
    }
}