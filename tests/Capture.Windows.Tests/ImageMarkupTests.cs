using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Security.Cryptography;
using Capture.App;
using Capture.Core;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Drawing;
using Xunit;
namespace Capture.Windows.Tests;
public sealed class ImageMarkupTests : IDisposable
{
    private readonly string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"capture-markup-"+Guid.NewGuid());
    private readonly ProjectStore store;
    public ImageMarkupTests()=>store=new(root);
    private async Task<Guide> Fixture(bool checker=false)
    {
        var guide=new Guide { Steps=[new(){AssetId="image"}] };var dir=System.IO.Path.Combine(store.DirectoryFor(guide.Id),"assets");Directory.CreateDirectory(dir);
        using var image=new Bitmap(640,360);using(var g=Graphics.FromImage(image)){g.Clear(Color.White);if(checker)for(int y=0;y<360;y+=4)for(int x=0;x<640;x+=4)if((x/4+y/4)%2==0)g.FillRectangle(Brushes.Black,x,y,4,4);}
        var file=System.IO.Path.Combine(dir,"image.png");image.Save(file,ImageFormat.Png);var bytes=await File.ReadAllBytesAsync(file);
        guide.Assets=[new("image","assets/image.png","image/png",640,360,Convert.ToHexString(SHA256.HashData(bytes)))];await store.SaveAsync(guide);return guide;
    }
    private static Bitmap Decode(ExportImage image)=>new(new MemoryStream(image.Png));
    private async Task<byte[]> Export(string format,Guide guide)
    {
        var file=System.IO.Path.Combine(root,"result."+format);Task<ExportImage> Render(Step s)=>ExportImageRenderer.RenderAsync(guide,s,store.DirectoryFor(guide.Id));
        if(format=="docx") {await DocumentExports.DocxAsync(guide,file,Render);using var doc=WordprocessingDocument.Open(file,false);var main=doc.MainDocumentPart!;using var input=main.GetPartById(main.Document!.Descendants<Blip>().First().Embed!).GetStream();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();}
        if(format=="markdown") {await DocumentExports.MarkdownAsync(guide,file,Render);using var zip=ZipFile.OpenRead(file);using var input=zip.GetEntry("assets/step-001.png")!.Open();using var output=new MemoryStream();input.CopyTo(output);return output.ToArray();}
        await DocumentExports.HtmlAsync(guide,file,Render);var html=await File.ReadAllTextAsync(file);const string prefix="data:image/png;base64,";var start=html.IndexOf(prefix,StringComparison.Ordinal)+prefix.Length;return Convert.FromBase64String(html[start..html.IndexOf('"',start)]);
    }
    [Theory][InlineData("docx")][InlineData("markdown")][InlineData("html")]
    public async Task EveryFormatIncludesStylesShapesTextAndCrop(string format)
    {
        var guide=await Fixture();var before=await File.ReadAllBytesAsync(System.IO.Path.Combine(store.DirectoryFor(guide.Id),"assets/image.png"));
        guide.Steps[0].Annotations=[new("r","rectangle",.1,.1,.2,.2){Fill="#00ff00",Stroke="#ff0000",StrokeWidth=4,Shadow=true},new("e","ellipse",.5,.1,.2,.2){Fill="#0000ff"},new("l","line",.1,.5,.25,.002){Stroke="#ff0000",StrokeWidth=5},new("a","arrow",.5,.5,.25,.1){Stroke="#008000",FlipX=true},new("t","text",.1,.65,.3,.25){Text="Saved",FontSize=30,Shadow=true},new("c","callout",.55,.65,.3,.25){Text="Check",FontSize=24,Fill="#ffff00"}];guide.Steps[0].Crop=new(.1,.1,.8,.8);
        using var bitmap=new Bitmap(new MemoryStream(await Export(format,guide)));Assert.Equal(512,bitmap.Width);Assert.Equal(288,bitmap.Height);
        Assert.Equal(Color.Lime.ToArgb(),bitmap.GetPixel(64,36).ToArgb());Assert.Equal(Color.Blue.ToArgb(),bitmap.GetPixel(320,36).ToArgb());Assert.Equal(Color.Yellow.ToArgb(),bitmap.GetPixel(386,209).ToArgb());
        var ink=0;for(int y=203;y<280;y++)for(int x=0;x<192;x++)if(bitmap.GetPixel(x,y).R<180)ink++;Assert.True(ink>50,"Text must be rasterized into export pixels.");Assert.Equal(before,await File.ReadAllBytesAsync(System.IO.Path.Combine(store.DirectoryFor(guide.Id),"assets/image.png")));
    }
    [Fact] public async Task ThickArrowHeadScalesWithStrokeWidth()
    {
        var guide=await Fixture();guide.Steps[0].Annotations=[new("a","arrow",.1,.5,.8,.001){Stroke="#008000",StrokeWidth=30}];
        using var bitmap=Decode(await ExportImageRenderer.RenderAsync(guide,guide.Steps[0],store.DirectoryFor(guide.Id)));
        Assert.Equal(Color.FromArgb(0,128,0).ToArgb(),bitmap.GetPixel(470,220).ToArgb());
        Assert.Equal(Color.White.ToArgb(),bitmap.GetPixel(300,220).ToArgb());
        Assert.Equal(Color.FromArgb(0,128,0).ToArgb(),bitmap.GetPixel(300,185).ToArgb());
    }
    [Fact] public async Task BlurChangesOnlyTheSelectedRegion()
    {
        var guide=await Fixture(true);using var before=Decode(await ExportImageRenderer.ReadSourceAsync(guide,"image",store.DirectoryFor(guide.Id)));guide.Steps[0].Annotations=[new("blur","blur",.2,.2,.4,.4){BlurRadius=12}];using var after=Decode(await ExportImageRenderer.RenderAsync(guide,guide.Steps[0],store.DirectoryFor(guide.Id)));
        Assert.Equal(before.GetPixel(10,10),after.GetPixel(10,10));Assert.InRange(after.GetPixel(200,120).R,60,195);Assert.NotEqual(before.GetPixel(200,120),after.GetPixel(200,120));
    }
    [Fact] public async Task PermanentEditsSanitizeSharedAssetsAndPortableExports()
    {
        var guide=await Fixture();guide.Steps[0].Annotations=[new("redact","redact",.1,.1,.3,.3){Fill="#000000"}];guide.Steps.Add(new(){AssetId="image",Annotations=[new("redact2","redact",.6,.1,.2,.2){Fill="#000000"}]});await store.SaveAsync(guide);
        var next=await PixelEditStorage.ApplyAsync(guide,"image",store);Assert.Single(next.PendingAssetDeletes);Assert.Throws<InvalidDataException>(()=>GuideJson.EnsurePrivacyApplied(next));var final=await PixelEditStorage.CleanupAsync(next,store);Assert.Empty(final.PendingAssetDeletes);Assert.All(final.Steps,s=>Assert.Empty(s.Annotations));
        Assert.False(File.Exists(System.IO.Path.Combine(store.DirectoryFor(guide.Id),"assets/image.png")));Assert.Single(final.Assets);Assert.All(final.Steps,s=>Assert.Equal(final.Assets[0].Id,s.AssetId));
        var bundle=System.IO.Path.Combine(root,"sanitized.capture");await store.ExportPortableAsync(final,bundle);using var zip=ZipFile.OpenRead(bundle);Assert.Equal(2,zip.Entries.Count);using var bytes=zip.GetEntry(final.Assets[0].RelativePath)!.Open();using var image=new Bitmap(bytes);Assert.Equal(Color.Black.ToArgb(),image.GetPixel(100,60).ToArgb());Assert.Equal(Color.Black.ToArgb(),image.GetPixel(430,60).ToArgb());
    }
    [Fact] public async Task BulkEditsSanitizeEveryImageAndAllSharedStepsTogether()
    {
        var guide = await Fixture();
        var secondPath = System.IO.Path.Combine(store.DirectoryFor(guide.Id), "assets/second.png");
        File.Copy(System.IO.Path.Combine(store.DirectoryFor(guide.Id), "assets/image.png"), secondPath);
        guide.Assets.Add(guide.Assets[0] with { Id = "second", RelativePath = "assets/second.png" });
        guide.Steps[0].Annotations = [new("redact1", "redact", .1,.1,.2,.2)];
        guide.Steps.Add(new() { AssetId = "image", Annotations = [new("redact2", "redact", .6,.1,.2,.2)] });
        guide.Steps.Add(new() { AssetId = "second", Annotations = [new("blur", "blur", .2,.2,.3,.3)] });
        await store.SaveAsync(guide);
        var applied = await PixelEditStorage.ApplyAllAsync(guide, store);
        Assert.Equal(2, applied.PendingAssetDeletes.Count);
        Assert.All(applied.Steps, step => Assert.Empty(step.Annotations));
        Assert.Equal(applied.Steps[0].AssetId, applied.Steps[1].AssetId);
        Assert.True(File.Exists(secondPath));
        Assert.Throws<InvalidDataException>(() => GuideJson.EnsurePrivacyApplied(applied));
        var final = await PixelEditStorage.CleanupAsync(applied, store);
        GuideJson.EnsurePrivacyApplied(final);
        Assert.False(File.Exists(secondPath));
        Assert.Equal(2, final.Assets.Count);
        using var image = Decode(await ExportImageRenderer.ReadSourceAsync(final, final.Steps[0].AssetId!, store.DirectoryFor(final.Id)));
        var editorRedact = ColorTranslator.FromHtml("#202833").ToArgb();
        Assert.Equal(editorRedact, image.GetPixel(100,60).ToArgb());
        Assert.Equal(editorRedact, image.GetPixel(430,60).ToArgb());
    }
    [Fact] public async Task DefaultRedactMatchesTheEditorPreviewColour()
    {
        // The editor draws a transparent-fill redaction as #202833; exports must render exactly what the editor shows.
        var guide=await Fixture();guide.Steps[0].Annotations=[new("redact","redact",.1,.1,.3,.3)];
        using var rendered=Decode(await ExportImageRenderer.RenderAsync(guide,guide.Steps[0],store.DirectoryFor(guide.Id)));
        Assert.Equal(ColorTranslator.FromHtml("#202833").ToArgb(),rendered.GetPixel(100,60).ToArgb());
        Assert.Equal(Color.White.ToArgb(),rendered.GetPixel(400,300).ToArgb());
    }
    [Fact] public async Task ApplyingPixelEditsKeepsEveryOtherElementExactlyInPlace()
    {
        // Mass-apply must only bake blur/redact pixels: same dimensions, same crop/cuts, same annotation coordinates.
        var guide=await Fixture(true);
        var arrow=new Annotation("arrow","arrow",.5,.5,.25,.1){Stroke="#008000"};
        guide.Steps[0].Annotations=[arrow,new("blur","blur",.1,.1,.2,.2)];
        guide.Steps[0].Crop=new(.05,.05,.9,.9);guide.Steps[0].Cuts=[new("horizontal",.3,.4)];
        var before=await ExportImageRenderer.RenderAsync(guide,guide.Steps[0],store.DirectoryFor(guide.Id));
        var applied=await PixelEditStorage.ApplyAsync(guide,"image",store);
        var step=applied.Steps[0];
        Assert.Equal(guide.Assets[0].Width,applied.Assets[0].Width);Assert.Equal(guide.Assets[0].Height,applied.Assets[0].Height);
        var kept=Assert.Single(step.Annotations);
        Assert.Equal("arrow",kept.Kind);
        Assert.Equal(new[]{arrow.X,arrow.Y,arrow.Width,arrow.Height},new[]{kept.X,kept.Y,kept.Width,kept.Height});
        Assert.Equal(guide.Steps[0].Crop,step.Crop);Assert.Equal(guide.Steps[0].Cuts,step.Cuts);
        var after=await ExportImageRenderer.RenderAsync(applied,step,store.DirectoryFor(applied.Id));
        // The flattened export is byte-identical before and after applying: nothing moves, nothing is lost.
        Assert.Equal(before.Png,after.Png);
    }
    [Fact] public async Task BulkRenderFailureRollsBackAllNewImagesAndPreservesSavedMetadata()
    {
        var guide = await Fixture();
        var dir = store.DirectoryFor(guide.Id);
        File.Copy(System.IO.Path.Combine(dir, "assets/image.png"), System.IO.Path.Combine(dir, "assets/second.png"));
        guide.Assets.Add(guide.Assets[0] with { Id = "second", RelativePath = "assets/second.png", Sha256 = new string('0',64) });
        guide.Steps[0].Annotations = [new("redact1", "redact", .1,.1,.2,.2)];
        guide.Steps.Add(new() { AssetId = "second", Annotations = [new("redact2", "redact", .1,.1,.2,.2)] });
        await store.SaveAsync(guide);
        var before = await File.ReadAllTextAsync(System.IO.Path.Combine(dir, "guide.json"));
        await Assert.ThrowsAsync<InvalidDataException>(() => PixelEditStorage.ApplyAllAsync(guide, store));
        Assert.Equal(before, await File.ReadAllTextAsync(System.IO.Path.Combine(dir, "guide.json")));
        Assert.Equal(2, Directory.GetFiles(System.IO.Path.Combine(dir, "assets")).Length);
        Assert.Empty(guide.PendingAssetDeletes);
    }
    [Fact] public async Task FailedSaveRetainsOriginal()
    {
        var guide=await Fixture();guide.Steps[0].Annotations=[new("a","redact",.1,.1,.3,.3)];var dir=store.DirectoryFor(guide.Id);var file=System.IO.Path.Combine(dir,"assets/image.png");var original=await File.ReadAllBytesAsync(file);Directory.CreateDirectory(System.IO.Path.Combine(dir,"guide.json.tmp"));
        Assert.NotNull(await Record.ExceptionAsync(()=>PixelEditStorage.ApplyAsync(guide,"image",store)));Assert.Equal(original,await File.ReadAllBytesAsync(file));Assert.Single(Directory.GetFiles(System.IO.Path.Combine(dir,"assets"),"*.png"));
    }
    [Fact] public async Task CleanupCanResumeAfterWriteFailure()
    {
        var guide=await Fixture();guide.Steps[0].Annotations=[new("a","redact",.1,.1,.3,.3)];var next=await PixelEditStorage.ApplyAsync(guide,"image",store);var temporary=System.IO.Path.Combine(store.DirectoryFor(guide.Id),"guide.json.tmp");Directory.CreateDirectory(temporary);
        Assert.NotNull(await Record.ExceptionAsync(()=>PixelEditStorage.CleanupAsync(next,store)));Directory.Delete(temporary);var recovered=await store.LoadAsync(guide.Id);Assert.Single(recovered.PendingAssetDeletes);var clean=await PixelEditStorage.CleanupAsync(recovered,store);Assert.Empty(clean.PendingAssetDeletes);GuideJson.EnsurePrivacyApplied(clean);
    }
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
