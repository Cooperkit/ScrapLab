using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace ScrapLab.WorldMap
{
    internal sealed partial class WorldVoxelField
    {
        private int sealedLength;
        internal int PackedPages, SharedPages;

        private sealed class PageComparer : IEqualityComparer<byte[]>
        {
            // Only an equality accelerator. Always compare every byte.
            public int GetHashCode(byte[] a)
            {
                unchecked
                {
                    int h = a.Length;
                    for (int i=0;i<a.Length;i+=4)
                        h = h*16777619 ^ (a[i] | a[i+1]<<8 | a[i+2]<<16 | a[i+3]<<24);
                    return h;
                }
            }

            public bool Equals(byte[] a,byte[] b)
            {
                if (ReferenceEquals(a,b)) return true;
                if (a.Length!=b.Length) return false;
                for(int i=0;i<a.Length;i++) if(a[i]!=b[i]) return false;
                return true;
            }
        }

        // The palette contains the complete byte (material and density).
        // Use as many bits as necessary and leave a varied page uncompressed.
        private sealed class PagePacker
        {
            private readonly byte[] slots = new byte[256];
            private readonly byte[] entries = new byte[16];
            private int used;
            internal byte[] Pack(byte[] a)
            {
                for(int i=0;i<used;i++) slots[entries[i]]=0;
                used=0;
                for(int i=0;i<4096;i++)
                {
                    byte value=a[i];
                    if(slots[value]!=0) continue;
                    if(used==16) return a;
                    entries[used]=value;
                    slots[value]=(byte)(++used);
                }
                if(used==1)return Uniform[a[0]];
                int bits=used==2?1:used<=4?2:4;
                int palette=1<<bits;
                var result=new byte[palette+512*bits];
                Buffer.BlockCopy(entries,0,result,0,used);
                for(int i=used;i<palette;i++)result[i]=a[0];
                int source=0;
                for(int j=palette;j<result.Length;j++)
                {
                    int value=0;
                    for(int bit=0;bit<8;bit+=bits) value|=(slots[a[source++]]-1)<<bit;
                    result[j]=(byte)value;
                }
                return result;
            }
        }

        private static byte SampleByte(byte[] data,int index)
        {
            if(data.Length==1)return data[0];
            if(data.Length==4096)return data[index];
            int bits=data.Length==514?1:data.Length==1028?2:4;
            int palette=1<<bits,bit=index*bits;
            return data[(data[palette+(bit>>3)]>>(bit&7))&(palette-1)];
        }

        // Intern only after all mutable operations, including saved edits.
        // No identical-page assumptions survive across snapshots or worlds.
        private void Seal(CancellationToken token)
        {
            if(sealedLength!=0)return;
            int size=16+Count*8;
            var intern=new Dictionary<byte[],byte[]>(Dense,new PageComparer());
            var packer=new PagePacker();
            var keys=new List<long>(chunks.Keys);
            foreach(long key in keys)
            {
                token.ThrowIfCancellationRequested();
                byte[] original=chunks[key],page;
                if(original.Length==1)continue;
                if(!intern.TryGetValue(original,out page))
                {
                    page=packer.Pack(original);
                    intern.Add(original,page);
                    if(page.Length>1)size+=page.Length;
                    if(page.Length>1 && page.Length!=4096)PackedPages++;
                }
                else if(page.Length>1)
                {
                    size+=4;
                    SharedPages++;
                }
                if(page.Length==1)Dense--;
                chunks[key]=page;
            }
            sealedLength=size;
        }

        // SLV2 uses the same signed chunk keys as SLV1. Modes 0 and 1 are
        // a constant or 4096 raw bytes, 2..4 carry 1/2/4 bit indices, and
        // mode 5 references a previous unique page in this stream.
        internal void Write(Stream stream)
        {
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                var ordinals = new Dictionary<byte[],int>();
                writer.Write(sealedLength==0?0x31564c53:0x32564c53);
                writer.Write(World);
                writer.Write(Count);
                writer.Write((int)Background);
                foreach (var pair in chunks)
                {
                    writer.Write((short)X(pair.Key)); writer.Write((short)Y(pair.Key)); writer.Write((short)Z(pair.Key));
                    byte[] page=pair.Value;
                    int previous;
                    if(page.Length==1)
                    {
                        writer.Write((byte)0);writer.Write(page[0]);
                    }
                    else if(sealedLength!=0 && ordinals.TryGetValue(page,out previous))
                    {
                        writer.Write((ushort)5);writer.Write(previous);
                    }
                    else
                    {
                        if(sealedLength!=0)ordinals.Add(page,ordinals.Count);
                        writer.Write((ushort)(page.Length==4096?1:page.Length==514?2:page.Length==1028?3:4));
                        writer.Write(page);
                    }
                }
            }
        }
    }
}
