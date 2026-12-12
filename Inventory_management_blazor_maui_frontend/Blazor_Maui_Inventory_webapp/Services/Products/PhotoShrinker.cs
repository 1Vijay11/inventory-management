#if WINDOWS
using System.Runtime.InteropServices.WindowsRuntime;   // byte[].AsBuffer() / IBuffer.ToArray()
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
#endif

namespace Blazor_Maui_Inventory_webapp.Services.Products;

/// <summary>
/// K3: the photo that will actually be uploaded (maybe smaller than the one the user picked).
/// </summary>
public class ShrunkPhoto
{
	public byte[] Bytes { get; set; } = Array.Empty<byte>();
	public string FileName { get; set; } = "";
	public string ContentType { get; set; } = "";
}

/// <summary>
/// K3: shrinks a product photo ON THE DEVICE before it's uploaded or queued offline: longest side 1600 px, JPEG quality 85.
/// A 3–8 MB phone photo becomes ~0.3–0.5 MB, so it uses far less mobile data at a market and less space in the offline queue.
///
/// The server ALWAYS shrinks again (K2: WebP, thumbnail, GPS removed), so this step is only a saving, never required:
/// if anything goes wrong here, the original photo is uploaded and nothing breaks.
///
/// Why platform code instead of a simple MAUI helper: phones often save a photo sideways plus a hidden note "rotate me".
/// Re-saving a photo drops that note, so a photo shrunk with a helper that ignores the note would arrive sideways for good.
/// Windows' and Android's own photo decoders apply the note while decoding, so the shrunk photo is already upright.
/// </summary>
public static class PhotoShrinker
{
	private const int MaxSide = 1600;
	private const int JpegQuality = 85;                  // 0–100
	private const int AlreadySmallBytes = 500 * 1024;    // 500 KB or less: upload as it is (not worth the work)

	public static async Task<ShrunkPhoto> ShrinkForUploadAsync(byte[] original, string fileName, string contentType)
	{
		var unchanged = new ShrunkPhoto { Bytes = original, FileName = fileName, ContentType = contentType };
		bool allowedType = UploadRules.IsAllowedImage(original);   // JPEG / PNG / WebP: what the server accepts

		// Small AND already a type the server takes: upload as it is.
		// (A small HEIC/GIF/BMP is still converted below, so it becomes a JPEG the server accepts.)
		if (original.Length <= AlreadySmallBytes && allowedType)
			return unchanged;

		try
		{
			byte[]? smaller = await ShrinkOnThisPlatformAsync(original);
			if (smaller is null)
				return unchanged;
			// Only use it if it really is smaller (a photo that's already tiny in pixels could come out bigger),
			// unless the original is a type the server refuses: then the converted JPEG is better even if bigger.
			if (smaller.Length >= original.Length && allowedType)
				return unchanged;

			var name = Path.GetFileNameWithoutExtension(fileName) + ".jpg";
			return new ShrunkPhoto { Bytes = smaller, FileName = name, ContentType = "image/jpeg" };
		}
		catch
		{
			return unchanged;   // can't shrink it here: the server will
		}
	}

	// Returns the shrunk JPEG, or null when this platform can't do it (the original is used then).
	private static async Task<byte[]?> ShrinkOnThisPlatformAsync(byte[] original)
	{
#if WINDOWS
		return await ShrinkOnWindowsAsync(original);
#elif ANDROID
		await Task.CompletedTask;   // (Android's decoder isn't async; this keeps one method shape for both)
		return ShrinkOnAndroid(original);
#else
		await Task.CompletedTask;
		return null;   // iOS/Mac: not built yet (the server still shrinks)
#endif
	}

#if WINDOWS
	private static async Task<byte[]> ShrinkOnWindowsAsync(byte[] original)
	{
		// Step 1: decode the photo, turned upright (RespectExifOrientation applies the "rotate me" note)
		using var input = new InMemoryRandomAccessStream();
		await input.WriteAsync(original.AsBuffer());
		input.Seek(0);
		var decoder = await BitmapDecoder.CreateAsync(input);
		using var upright = await decoder.GetSoftwareBitmapAsync(
			BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform(),
			ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);

		// Step 2: work out the new size (same shape, longest side at most 1600; never bigger than it was)
		double scale = Math.Min(1.0, (double)MaxSide / Math.Max(upright.PixelWidth, upright.PixelHeight));
		uint newWidth = (uint)Math.Max(1, Math.Round(upright.PixelWidth * scale));
		uint newHeight = (uint)Math.Max(1, Math.Round(upright.PixelHeight * scale));

		// Step 3: save as JPEG at that size. The upright bitmap has no metadata, so none is written (no GPS either).
		using var output = new InMemoryRandomAccessStream();
		var options = new BitmapPropertySet
		{
			{ "ImageQuality", new BitmapTypedValue(JpegQuality / 100.0, Windows.Foundation.PropertyType.Single) }
		};
		var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, options);
		encoder.SetSoftwareBitmap(upright);
		encoder.BitmapTransform.ScaledWidth = newWidth;
		encoder.BitmapTransform.ScaledHeight = newHeight;
		encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;   // good quality when shrinking
		await encoder.FlushAsync();

		// Step 4: copy the result into a normal byte array
		var buffer = new Windows.Storage.Streams.Buffer((uint)output.Size);
		output.Seek(0);
		await output.ReadAsync(buffer, (uint)output.Size, InputStreamOptions.None);
		return buffer.ToArray();
	}
#endif

#if ANDROID
	private static byte[]? ShrinkOnAndroid(byte[] original)
	{
		// ImageDecoder (Android 9 / API 28+) applies the "rotate me" note while decoding. Older phones: let the server do it.
		if (!OperatingSystem.IsAndroidVersionAtLeast(28))
			return null;

		// Step 1: decode at a smaller size straight away (the listener picks the size once the decoder knows the photo's size)
		var source = Android.Graphics.ImageDecoder.CreateSource(Java.Nio.ByteBuffer.Wrap(original));
		using var bitmap = Android.Graphics.ImageDecoder.DecodeBitmap(source, new AndroidSizePicker());

		// Step 2: save as JPEG (no metadata is written, so no GPS)
		using var output = new MemoryStream();
		bitmap.Compress(Android.Graphics.Bitmap.CompressFormat.Jpeg!, JpegQuality, output);
		return output.ToArray();
	}

	// Android calls OnHeaderDecoded once it has read the photo's size, before decoding the pixels.
	// Decoding straight to the small size uses far less memory than decoding a 12 MP photo and shrinking it afterwards.
	// [SupportedOSPlatform]: tells the compiler this class is only used on Android 9+ (ShrinkOnAndroid checks first).
	[System.Runtime.Versioning.SupportedOSPlatform("android28.0")]
	private class AndroidSizePicker : Java.Lang.Object, Android.Graphics.ImageDecoder.IOnHeaderDecodedListener
	{
		public void OnHeaderDecoded(Android.Graphics.ImageDecoder decoder, Android.Graphics.ImageDecoder.ImageInfo info,
			Android.Graphics.ImageDecoder.Source source)
		{
			int width = info.Size.Width;
			int height = info.Size.Height;
			double scale = Math.Min(1.0, (double)MaxSide / Math.Max(width, height));
			decoder.SetTargetSize((int)Math.Max(1, Math.Round(width * scale)), (int)Math.Max(1, Math.Round(height * scale)));
			decoder.Allocator = Android.Graphics.ImageDecoderAllocator.Software;   // a normal bitmap we can save as JPEG
		}
	}
#endif
}
