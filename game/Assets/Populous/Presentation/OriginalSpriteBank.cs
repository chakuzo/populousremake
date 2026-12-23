using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PopulousRemake
{
    internal sealed class OriginalSpriteBank
    {
        internal sealed class Tile
        {
            public readonly int Width, Height;
            public readonly short[] Indices;
            public Tile(int width, int height)
            {
                Width = width;
                Height = height;
                Indices = new short[width * height];
                Array.Fill(Indices, (short)-1);
            }
        }

        private readonly byte[] bank;
        private readonly int count;
        private readonly Dictionary<int, Tile> decoded = new Dictionary<int, Tile>();
        internal readonly Color32[] Palette = new Color32[256];

        internal OriginalSpriteBank(string bankFile, string paletteFile)
        {
            bank = File.ReadAllBytes(bankFile);
            if (bank.Length < 8 || bank[0] != 'P' || bank[1] != 'S' || bank[2] != 'F' || bank[3] != 'B')
                throw new InvalidDataException("Expected a PSFB sprite bank.");
            count = BitConverter.ToInt32(bank, 4);
            if (count <= 0 || count > (bank.Length - 8) / 8)
                throw new InvalidDataException("Truncated HSPR sprite directory.");
            var palette = File.ReadAllBytes(paletteFile);
            if (palette.Length != 1024) throw new InvalidDataException("Expected a 256-entry RGBX landscape palette.");
            for (int i = 0; i < Palette.Length; i++)
                Palette[i] = new Color32(palette[i * 4], palette[i * 4 + 1], palette[i * 4 + 2], 255);
        }

        internal Tile GetTile(int id)
        {
            if (decoded.TryGetValue(id, out var tile)) return tile;
            if (id < 0 || id >= count) throw new InvalidDataException($"Missing HSPR sprite {id}.");
            int header = 8 + id * 8;
            int width = BitConverter.ToUInt16(bank, header);
            int height = BitConverter.ToUInt16(bank, header + 2);
            int cursor = BitConverter.ToInt32(bank, header + 4);
            if (width > 512 || height > 512 || cursor < 8 + count * 8 || cursor >= bank.Length)
                throw new InvalidDataException($"Invalid HSPR sprite header {id}.");
            tile = new Tile(width, height);
            for (int y = 0; y < height; y++)
            {
                int x = 0;
                while (true)
                {
                    if (cursor >= bank.Length) throw new InvalidDataException($"Truncated HSPR sprite {id}.");
                    int run = (sbyte)bank[cursor++];
                    if (run == 0) break;
                    if (x + Math.Abs(run) > width || (run > 0 && run > bank.Length - cursor))
                        throw new InvalidDataException($"Invalid HSPR scanline {id}.");
                    if (run < 0) x -= run;
                    else for (int i = 0; i < run; i++) tile.Indices[y * width + x++] = bank[cursor++];
                }
            }
            decoded.Add(id, tile);
            return tile;
        }
    }
}
