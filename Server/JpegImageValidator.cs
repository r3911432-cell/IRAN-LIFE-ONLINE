namespace IranLifeOnline.Server;

/// <summary>
/// Validates JPEG framing and image dimensions without decoding or re-encoding pixels.
/// This is a lightweight upload guard, not a substitute for a production image pipeline.
/// </summary>
public static class JpegImageValidator
{
    public const int MaximumWidth = 1920;
    public const int MaximumHeight = 1080;

    public static bool TryGetDimensions(
        byte[]? bytes,
        out int width,
        out int height)
    {
        width = 0;
        height = 0;

        if (bytes is null ||
            bytes.Length is < 16 or > FinstagramStore.MaximumPhotoBytes)
        {
            return false;
        }

        return TryGetDimensions(bytes.AsSpan(), out width, out height);
    }

    private static bool TryGetDimensions(
        ReadOnlySpan<byte> bytes,
        out int width,
        out int height)
    {
        width = 0;
        height = 0;

        if (bytes.Length < 16 ||
            bytes[0] != 0xFF || bytes[1] != 0xD8 ||
            bytes[^2] != 0xFF || bytes[^1] != 0xD9)
        {
            return false;
        }

        var offset = 2;
        var foundFrame = false;
        var foundScan = false;

        // JPEG dimensions are stored in a Start Of Frame marker before the
        // Start Of Scan. Segment lengths include their own two length bytes.
        while (offset < bytes.Length - 2)
        {
            if (bytes[offset] != 0xFF)
            {
                return false;
            }

            while (offset < bytes.Length - 2 && bytes[offset] == 0xFF)
            {
                offset++;
            }

            if (offset >= bytes.Length - 2)
            {
                return false;
            }

            var marker = bytes[offset++];
            if (marker == 0xD9 || marker == 0x00 || marker == 0xD8 ||
                marker is >= 0xD0 and <= 0xD7)
            {
                return false;
            }

            // TEM is the only standalone marker allowed in the header.
            if (marker == 0x01)
            {
                continue;
            }

            if (offset + 2 > bytes.Length - 2)
            {
                return false;
            }

            var segmentLength = (bytes[offset] << 8) | bytes[offset + 1];
            if (segmentLength < 2 || offset + segmentLength > bytes.Length - 2)
            {
                return false;
            }

            if (IsStartOfFrame(marker))
            {
                if (foundFrame || segmentLength < 11)
                {
                    return false;
                }

                var precision = bytes[offset + 2];
                var candidateHeight = (bytes[offset + 3] << 8) | bytes[offset + 4];
                var candidateWidth = (bytes[offset + 5] << 8) | bytes[offset + 6];
                var componentCount = bytes[offset + 7];
                var expectedLength = 8 + (3 * componentCount);

                if (precision is < 1 or > 16 ||
                    componentCount is < 1 or > 4 ||
                    segmentLength != expectedLength ||
                    candidateWidth is < 1 or > MaximumWidth ||
                    candidateHeight is < 1 or > MaximumHeight)
                {
                    return false;
                }

                width = candidateWidth;
                height = candidateHeight;
                foundFrame = true;
            }

            if (marker == 0xDA)
            {
                if (!foundFrame || segmentLength < 8)
                {
                    return false;
                }

                var scanComponentCount = bytes[offset + 2];
                if (scanComponentCount is < 1 or > 4 ||
                    segmentLength != 6 + (2 * scanComponentCount))
                {
                    return false;
                }

                var scanDataOffset = offset + segmentLength;
                foundScan = scanDataOffset < bytes.Length - 2;
                break;
            }

            offset += segmentLength;
        }

        if (!foundFrame || !foundScan)
        {
            width = 0;
            height = 0;
            return false;
        }

        return true;
    }

    private static bool IsStartOfFrame(byte marker)
    {
        return marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or
            0xC5 or 0xC6 or 0xC7 or
            0xC9 or 0xCA or 0xCB or
            0xCD or 0xCE or 0xCF;
    }
}
