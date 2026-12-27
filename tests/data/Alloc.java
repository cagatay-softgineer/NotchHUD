import java.util.*;
public class Alloc { public static void main(String[] a) throws Exception { long end=System.currentTimeMillis()+Long.parseLong(a[0])*1000; List<byte[]> keep=new ArrayList<>(); Random r=new Random(1); long n=0;
 while(System.currentTimeMillis()<end){ for(int i=0;i<2000;i++){ byte[] b=new byte[1024+r.nextInt(4096)]; if(keep.size()<60000) keep.add(b); else keep.set(r.nextInt(keep.size()),b); n++; } if(n%60000==0) Thread.sleep(1);} System.out.println(n);} }
