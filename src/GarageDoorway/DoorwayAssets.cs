// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;

namespace GarageDoorway
{
    internal enum DoorwayAsset
    {
        Opening,
        Frame,
        Lamp
    }

    internal sealed class DoorwayAssets
    {
        private const int Magic = 0x31445747; // GWD1
        private const int MaximumSectionSize = 64 * 1024 * 1024;
        private readonly string path;

        internal DoorwayAssets(string directory, bool summerCar)
        {
            path = Path.Combine(directory, summerCar ? "GarageDoorwayMSC.bin" : "GarageDoorwayMWC.bin");
        }

        internal BinaryReader Open(DoorwayAsset asset)
        {
            using (BinaryReader file = new BinaryReader(File.OpenRead(path)))
            {
                if (file.ReadInt32() != Magic)
                    throw new IOException("Unknown Garage Doorway asset format.");

                int[] lengths = { file.ReadInt32(), file.ReadInt32(), file.ReadInt32() };
                long offset = file.BaseStream.Position;
                long totalSize = offset;
                for (int i = 0; i < lengths.Length; i++)
                {
                    int length = lengths[i];
                    if (length <= 0 || length > MaximumSectionSize)
                        throw new IOException("Invalid Garage Doorway asset section size.");

                    if (i < (int)asset)
                        offset += length;
                    totalSize += length;
                }

                if (totalSize != file.BaseStream.Length)
                    throw new IOException("Garage Doorway asset size does not match its header.");

                file.BaseStream.Position = offset;
                int sectionSize = lengths[(int)asset];
                byte[] data = file.ReadBytes(sectionSize);
                if (data.Length != sectionSize)
                    throw new EndOfStreamException("Garage Doorway asset section is incomplete.");

                return new BinaryReader(new MemoryStream(data, false));
            }
        }
    }
}
