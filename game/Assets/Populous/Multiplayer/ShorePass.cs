using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PopulousRemake
{
    // Keep one opaque seat pass per endpoint and entered name. Neither the
    // room key nor the other players' passes belong in the guest's settings.
    internal static class ShorePass
    {
        private static string Location(string root,string address,string player)
        {
            using var sha=SHA256.Create();
            var key=sha.ComputeHash(Encoding.UTF8.GetBytes(address+"\n"+player.ToUpperInvariant()));
            return Path.Combine(root,"Seats",new Guid(new ArraySegment<byte>(key,0,16).ToArray()).ToString("N")+".seat");
        }

        internal static string Find(string root,string address,string player)
        {
            try
            {
                string path=Location(root,address,player);
                if(!File.Exists(path) || new FileInfo(path).Length!=32)return "";
                string token=File.ReadAllText(path);
                return Guid.TryParseExact(token,"N",out _)?token:"";
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
            { return ""; }
        }

        internal static bool Remember(string root,string address,string player,string pass)
        {
            if(!Guid.TryParseExact(pass,"N",out _))return false;
            try
            {
                string path=Location(root,address,player);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    File.WriteAllText(temp,pass,new UTF8Encoding(false));
                    if(File.Exists(path))File.Replace(temp,path,null);
                    else File.Move(temp,path);
                }
                finally { if(File.Exists(temp))File.Delete(temp); }
                return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            { return false; }
        }
    }
}
