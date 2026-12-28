using System;using System.IO;using System.Threading;
namespace ScrapLab.WorldMap {
 // Installed TGA -> bounded native mip. Runs behind the host preparation gate;
 // full-resolution pixels never reach the browser or its main thread.
 internal static class WorldMapCharacterTexture {
  internal static bool IsGrayscale(string path){
   if(!path.EndsWith(".tga",StringComparison.OrdinalIgnoreCase))return false;
   using(var stream=File.OpenRead(path))using(var r=new BinaryReader(stream)){byte[] h=r.ReadBytes(18);if(h.Length!=18||h[1]!=0||(h[2]!=2&&h[2]!=10)||(h[16]!=24&&h[16]!=32))return false;
    int width=h[12]|h[13]<<8,height=h[14]|h[15]<<8;if(width<1||height<1||width>4096||height>4096)return false;stream.Position+=h[0];int cursor=0,total=width*height;
    while(cursor<total){int packet=h[2]==10?r.ReadByte():0,count=h[2]==10?(packet&127)+1:1;bool repeated=(packet&128)!=0;if(cursor+count>total)throw new InvalidDataException("Character texture packet overflow.");for(int i=0;i<(repeated?1:count);i++){int b=r.ReadByte(),g=r.ReadByte(),red=r.ReadByte();if(h[16]==32)r.ReadByte();if(Math.Abs(b-g)>2||Math.Abs(g-red)>2)return false;}cursor+=count;}return true;
   }
  }
  internal static byte[] Mip(string path,int maximum,bool color,CancellationToken token){
   if(path.EndsWith(".tco",StringComparison.OrdinalIgnoreCase))return WorldCharacterTextureBlocks.Mip(path,maximum,token);
   using(var stream=File.OpenRead(path))using(var reader=new BinaryReader(stream)){
    byte[] header=reader.ReadBytes(18);
    if(header.Length==18&&header[1]==1&&header[7]==24&&(header[2]==1||header[2]==9)){
     // Indexed 24-bit gradient lookup used by the quest character's hair.
     // Keep this scalar map in its authored range and bottom-up orientation.
     if(maximum<1||maximum>WorldVoxelTexture.Width)throw new InvalidDataException("Invalid gradient size.");
     byte[] rgb=WorldVoxelTexture.Reduce(File.ReadAllBytes(path),maximum,new ulong[maximum*maximum]);
     byte[] image=new byte[18+maximum*maximum*4];
     image[2]=2;image[12]=image[14]=(byte)maximum;image[13]=image[15]=(byte)(maximum>>8);image[16]=32;image[17]=8;
     for(int i=0,j=18;i<rgb.Length;i+=3,j+=4){image[j]=rgb[i+2];image[j+1]=rgb[i+1];image[j+2]=rgb[i];image[j+3]=255;}
     return image;
    }
    if(header.Length!=18||header[1]!=0||(header[2]!=2&&header[2]!=10)||(header[16]!=24&&header[16]!=32))throw new InvalidDataException("Unsupported character TGA.");
    int width=header[12]|header[13]<<8,height=header[14]|header[15]<<8,channels=header[16]/8;
    if(width<1||height<1||width>4096||height>4096||stream.Length>32L*1024*1024)throw new InvalidDataException("Character TGA exceeds its limits.");
    stream.Position+=header[0];byte[] pixels=new byte[width*height*4];int cursor=0,total=width*height;
    while(cursor<total){token.ThrowIfCancellationRequested();int packet=header[2]==10?reader.ReadByte():0,count=header[2]==10?(packet&127)+1:1;bool repeated=(packet&128)!=0;
     if(cursor+count>total)throw new InvalidDataException("Character TGA packet overflow.");byte b=0,g=0,r=0,a=255;
     for(int i=0;i<count;i++){if(!repeated||i==0){b=reader.ReadByte();g=reader.ReadByte();r=reader.ReadByte();a=channels==4?reader.ReadByte():(byte)255;}int index=(cursor++)*4;pixels[index]=b;pixels[index+1]=g;pixels[index+2]=r;pixels[index+3]=a;}
    }
    var linear=new double[256];for(int i=0;i<256;i++){double c=i/255.0;linear[i]=c<=.04045?c/12.92:Math.Pow((c+.055)/1.055,2.4);}
    while(Math.Max(width,height)>maximum){token.ThrowIfCancellationRequested();int w=Math.Max(1,width/2),h=Math.Max(1,height/2);byte[] next=new byte[w*h*4];
     for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<4;c++){double sum=0;int n=0;for(int dy=0;dy<2;dy++)for(int dx=0;dx<2;dx++){int sx=x*2+dx,sy=y*2+dy;if(sx>=width||sy>=height)continue;byte v=pixels[(sy*width+sx)*4+c];sum+=color&&c<3?linear[v]:v/255.0;n++;}double value=sum/n;if(color&&c<3)value=value<=.0031308?value*12.92:1.055*Math.Pow(value,1/2.4)-.055;next[(y*w+x)*4+c]=(byte)Math.Max(0,Math.Min(255,Math.Round(value*255)));}
     pixels=next;width=w;height=h;
    }
    var result=new byte[18+pixels.Length];result[2]=2;result[12]=(byte)width;result[13]=(byte)(width>>8);result[14]=(byte)height;result[15]=(byte)(height>>8);result[16]=32;result[17]=(byte)((header[17]&48)|8);Buffer.BlockCopy(pixels,0,result,18,pixels.Length);return result;
   }
  }
 }
}
