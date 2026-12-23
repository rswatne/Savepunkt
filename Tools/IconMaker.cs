using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Collections.Generic;
class IconMaker {
 static void Main(){
 var images=new List<byte[]>();int[] sizes={16,20,24,32,40,48,64,128,256};
 foreach(int size in sizes){
 using(var canvas=new Bitmap(size,size))
 using(var g=Graphics.FromImage(canvas)){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(size/100f,size/100f);
 var plate=new GraphicsPath();plate.AddArc(3,3,42,42,180,90);plate.AddArc(55,3,42,42,270,90);plate.AddArc(55,55,42,42,0,90);plate.AddArc(3,55,42,42,90,90);plate.CloseFigure();
 using(var blue=new LinearGradientBrush(new Point(20,0),new Point(70,96),Color.FromArgb(45,144,236),Color.FromArgb(9,49,118)))g.FillPath(blue,plate);
 foreach(int y in new[]{65,50,35}){
 using(var ink=new SolidBrush(y==35?Color.White:y==50?Color.FromArgb(137,216,255):Color.FromArgb(75,167,255))){
 var layer=new[]{new Point(50,y-17),new Point(84,y),new Point(50,y+17),new Point(16,y)};
 g.FillPolygon(ink,layer);
 using(var outline=new Pen(Color.FromArgb(16,76,153),3))g.DrawPolygon(outline,layer);
 }}
 using(var ms=new MemoryStream()){canvas.Save(ms,ImageFormat.Png);images.Add(ms.ToArray());}
 }}
 using(var bin=new BinaryWriter(File.Create("Savepunkt.ico"))){
 bin.Write((short)0);bin.Write((short)1);bin.Write((short)sizes.Length);
 int offset=6+16*sizes.Length;
 for(int i=0;i<sizes.Length;i++){
 bin.Write((byte)sizes[i]);bin.Write((byte)sizes[i]);bin.Write((short)0);bin.Write((short)1);bin.Write((short)32);
 bin.Write(images[i].Length);bin.Write(offset);offset+=images[i].Length;
 }
 foreach(var bytes in images)bin.Write(bytes);
 }}
}
