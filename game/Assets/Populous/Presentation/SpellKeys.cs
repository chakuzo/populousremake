using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PopulousRemake
{
    // A spell owns one chord, shared by every view of the spellbook. Keep
    // settings local to this machine and entirely out of match journals.
    internal sealed class SpellKeys
    {
        private const string Preference="Suncrest.SpellKeys.1";
        private const int Count=22;
        private const int Control=256,Shift=512;
        private readonly int[] slots=new int[Count];
        private readonly string[] names=new string[Count];
        internal bool OnRelease;
        internal string Label(int id)=>names[id];
        internal bool Has(int id)=>slots[id]!=0;
        internal static Key Physical(int code)=>(Key)(code&255);

        internal static int Chord(Key key,bool control,bool shift)=>
            (int)key+(control?Control:0)+(shift?Shift:0);

        internal static bool Available(int code)
        {
            var key=Physical(code);
            if(code<0 || code>=Control+Shift)return false;
            if(IsNumber(key))return code<Control;
            // Map bookmarks use plain and shifted C. Ctrl+C is Convert.
            if(key==Key.C)return code==Control+(int)Key.C;
            return key is Key.J or Key.I or Key.K or Key.L or Key.Y or Key.U or Key.M or Key.O or
                Key.LeftBracket or Key.RightBracket or Key.Semicolon or Key.Quote or Key.Slash or Key.Backslash or
                Key.Comma or Key.Backquote or Key.Minus or Key.Equals;
        }

        private static bool IsNumber(Key key)=>(uint)((int)key-(int)Key.Numpad0)<=9;
        private static string Name(int code)
        {
            if(code==0)return null;
            var key=Physical(code);
            string symbol=key switch
            {
                Key.LeftBracket=>"[",Key.RightBracket=>"]",Key.Semicolon=>";",Key.Quote=>"'",
                Key.Slash=>"/",Key.Backslash=>"\\",Key.Comma=>",",Key.Backquote=>"\u0060",Key.Minus=>"-",Key.Equals=>"=",
                _ when IsNumber(key)=>"Num "+((int)key-(int)Key.Numpad0),
                _=>key.ToString()
            };
            return code>=Shift?"Shift "+symbol:code>=Control?"Ctrl "+symbol:symbol;
        }

        internal int Owner(int code)
        {
            if(code==0)return -1;
            for(int i=2;i<Count;i++)if(slots[i]==code)return i;
            return -1;
        }

        private void Set(int id,int code)
        {
            slots[id]=code;
            names[id]=Name(code);
        }

        internal void Assign(int id,int code)
        {
            int other=Owner(code);
            if(other>=2 && other!=id)Set(other,slots[id]);
            Set(id,code);
        }

        internal void Preset(bool full)
        {
            for(int i=2;i<Count;i++)Set(i,0);
            Set(2,(int)Key.J);
            Set(3,(int)Key.I);
            Set(5,(int)Key.K);
            Set(6,(int)Key.U);
            Set(7,(int)Key.Y);
            Set(12,(int)Key.L);
            Set(17,Control+(int)Key.C);
            Set(19,(int)Key.M);
            if(!full)return;
            // Keep the eight familiar keys. Shift selects the spell directly
            // below a key on the top row, except for the map bookmark at C.
            Set(4,(int)Key.O);
            Set(11,(int)Key.LeftBracket);
            Set(10,Shift+(int)Key.J);
            Set(15,Shift+(int)Key.I);
            Set(14,Shift+(int)Key.K);
            Set(8,(int)Key.RightBracket);
            Set(16,Shift+(int)Key.L);
            Set(13,Shift+(int)Key.Y);
            Set(9,Shift+(int)Key.U);
            Set(18,Shift+(int)Key.M);
            Set(20,Shift+(int)Key.O);
            Set(21,Shift+(int)Key.LeftBracket);
        }

        internal void CopyFrom(SpellKeys source)
        {
            OnRelease=source.OnRelease;
            Array.Copy(source.slots,slots,Count);
            Array.Copy(source.names,names,Count);
        }

        private static bool Temporary=>Array.IndexOf(Environment.GetCommandLineArgs(),"--session-controls")>=0;
        internal static SpellKeys Load()
        {
            var keys=new SpellKeys();
            // A fresh profile casts from the rail. Preserve any shortcuts a
            // player explicitly saved in Settings.
            if(!Temporary)keys.Read(PlayerPrefs.GetString(Preference,""));
            return keys;
        }

        internal bool Read(string text)
        {
            if(string.IsNullOrEmpty(text))return false;
            var words=text.Split(',');
            if(words.Length!=Count-1 || words[0] is not ("0" or "1"))return false;
            var next=new SpellKeys {OnRelease=words[0]=="1"};
            for(int i=2;i<Count;i++)
            {
                if(!int.TryParse(words[i-1],out int code) || code!=0 && (!Available(code) || next.Owner(code)>=0))return false;
                next.Set(i,code);
            }
            CopyFrom(next);
            return true;
        }

        internal string Encode()
        {
            var words=new string[Count-1];
            words[0]=OnRelease?"1":"0";
            for(int i=2;i<Count;i++)words[i-1]=slots[i].ToString();
            return string.Join(",",words);
        }

        internal void Save()
        {
            if(Temporary)return;
            PlayerPrefs.SetString(Preference,Encode());
            PlayerPrefs.Save();
        }

        internal int Pressed(Keyboard keys,out Key physical)
        {
            physical=Key.None;
            if(keys.altKey.isPressed || keys.leftMetaKey.isPressed || keys.rightMetaKey.isPressed)return -1;
            int modifier=(keys.ctrlKey.isPressed?Control:0)+(keys.shiftKey.isPressed?Shift:0);
            for(int id=2;id<Count;id++)
            {
                int code=slots[id];
                if(code==0 || (code&~255)!=modifier)continue;
                var key=Physical(code);
                if(!keys[key].wasPressedThisFrame)continue;
                physical=key;
                return id;
            }
            return -1;
        }
    }
}
