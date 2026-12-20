internal static class KaizenLogo
{
    public static readonly Lazy<(byte[] Rgba, int Width, int Height)> Wordmark = new(() => Png.DecodeRgba(Convert.FromBase64String(WordmarkPng)));
    public static readonly Lazy<(byte[] Rgba, int Width, int Height)> Monogram = new(() => Png.DecodeRgba(Convert.FromBase64String(MonogramPng)));

    const string WordmarkPng =
        "iVBORw0KGgoAAAANSUhEUgAAAVAAAABECAYAAADX2G3gAAAACXBIWXMAAAsSAAALEgHS3X78AAAM" +
        "+klEQVR4nO2dX4hjdxXHf8mMgap1NgiiYN1VUBDUyfYlin8mGd9scQNDEbU4M2CLtg+bFfwLupkW" +
        "WW3BzTxoCwqbEdfqQ9hZaH2ySUYqJQ+2GfXJgmZUUAolk3WtkO5M5GTPnb2Tuff+zr333L85HxgY" +
        "8ufmd/997/mdc37nZMbjseJmVMyfUUqdmdrsKaVUweNPdSxe6+e6gz774AVBEIi4FlAUxxIKZMn0" +
        "1lLEB33H9D8ILohrR0RWEISgIAvoqJgHsazFQCjdAsJay3UHVlasIAiCZ7QCOirmYdpdT6BwTgNC" +
        "Ws11B714DUsQhKTiKKCjYn5NKXUlRWd3iCLaiMFYBEFIOLYCOirmQWRWU3qCN3PdQTUG4xAEIcFk" +
        "rYY+KubrKRZP4DzuoyAIgmdOWKApnLY7sS7TeUEQvHJMQDFFCYIsCzNyRMEnWpBUJ0EQvDA9hW/M" +
        "kHgq3FexQAVB8MSRgGKeZ9JTlbywhPsuCILgCrMFOstR6bUYjEEQhIQx8YGOinlYpz6Y5ZOX6w4y" +
        "MRiGIAgJwrBAvRb5SA0yjRcEwS2GgIp4yDEQBMEllon0giAIgh6Zwt9hun6pIAiCI4aAnpLDJAIq" +
        "CII75oM4Xtn7v6Ay73rP5P/xH15Qhy+9wLZt2G526T6l7l5Q43/9XR0++0u2bQuCILjBSGOC5ZuL" +
        "vo/c3QvqTU89qzLv/9Cxlw+fe0bdeuwR39uev3BJZe/7/LGXx6/8Wb3x1fuV+s/Q3/aV2s11B+LK" +
        "EISU0Wy3rFoMTVgpL/sqtG4IKEtjpLmvXVJzn/uK5Xu3vvGgOtx5ztN2Mx/4sJr/3k9OCLPBweXv" +
        "qINfPeVp22a4ckFHxXzN4e2+1wImo2K+QvRXk38Dc4B1iyh6ue5gmzZKx99ac3KV5LoDy+OmOZ5B" +
        "0LCqj6AbPzcOx6OkyRrZz3UHLNXGNMe+47XTQ7Pd0u1DY6W87LpGRbPdgvujYmo7dJr41R2jDZBS" +
        "anulvLxP+RLrFH4ytXZ4z4uAwvdAPNVb3+b4GQ4BZeSiw6Z23K6/R5GD75wjfPw6dhCgUtWMFxhC" +
        "oZlcd0C6qBxY0ywXtrtZdePjxuipNY1u/NzYHY+S7phAJ4lcd8Cxwk537L1acLp9sDsHJ0ALs4rn" +
        "x2stjyX8gzKeV5rt1nUUUsd7lTWNKfPOe+zfQ5+oG+Ye+paaf+IXjuIJgC80raDV2SeIJ/gwLuS6" +
        "gwpV6IjWp8KLMmwrUPDHKhZFTy3NdutUs90CY+FvUOOXuRDSORTSPlrLlsQzDxT8nU9eVXNf/ibp" +
        "42kMJIG44Q1wjXBh7MIT3cO0reriojuP5Q6F5JBaEUVR66NwBgm4ANoo1CfIxm0JI/g7IRCV/dRn" +
        "SJ8//N1v2KL82EAvcvCc9IhdAaA9ScFtszwX1qcZsUKTR+pEtNluwVS9HXLpzfPNduuEuyJWFiik" +
        "P1lF8e1gie4fJ/J8WGw10iY4v2HKXvbR28mN9WmwKlZoIkmNiKLlGVXHjKVmu3XsOAaSB+oFpwi+" +
        "FVyR97iA1m+DmE4GDu41r0EdFEGvwluLoPzfDsM2qMGfTa+RZaZxBgWIqGIKLEUC+DwhsEP87SF+" +
        "Fv56dhF9FOQCXtOUe2+12W7B9iZT+ugFFHJHn7iqMvd+nPb5mzfUra9/kTU5P2owVYQSaeZqy1zz" +
        "Mf2BG7EWZhuUXHfgy82E1hdFQH31yPI7zhCAc9dJcB8w6nW7CZ+lpCJhHij81VFM6wQhrYElCtuP" +
        "VEAn+Z1PXnWM3pthTJqPBWgJbhOffBAoqvgVLvxNJ9/qEC/Uyw6faSShehX6ebcJ4jlEi953rmsC" +
        "uIKWaKJEFK1PXcAIzmPFa3I8fq+A03Sne2QBLdZ6ZD7QI38nUTzB3/nGg59Mk3hWMVBEEc8NDBRx" +
        "WH26QFAdo/l7Dp+JfRsUFM8OUTxLKRNP3U1yBRcFJAnKeNf8rixSt4V0Dd1kjr+logoiQWL8/Hd/" +
        "rM3vNLj1+KPcwaIogfSkDlp4uunIHgaKWKLfROvTSNfQ/WZsI/LoT+4THk672JXVVQZDAiilUER1" +
        "D+ytlfIy50NQFyNYhAT+cKfwNmvlbbl5YzJlH//lT6EOM2CoNQd8BYps0OWJ1o3fgyke+mbtsgEm" +
        "VqiPgEsgoGW8TXg47aBLhO34ci2JVj6XFcMDAY9DR3MckjSd1wkoy9JVAwg64WokpwUsZ8KzQO96" +
        "i8pt/5EsnuOXfq9GlY+kTTwpDDGYwX1zlzQXw9DiIkyUFYoWFSU/cAsCPswPp1iBVnWaLFGnc7q3" +
        "Ul4OYhahMw5KoQlo5oMF8pT94NdPpypY5AJjShmERUDxfR4TFByHzhda4RmePzB/lpIfuJHkVB43" +
        "pFBE7QgqI0QryvFaygkpSo8/qg5+9O0YDCYSFoPIsST0/LeyPg20wutvdP7BNCXKkr51Ln9yUkiD" +
        "iGKFpVgSGwEd//sfE6tTCiSrixBkwigyF66tTwOCFXo6qhsP6wVQlrwaq7ZSXVzDjqSLaEDTcwra" +
        "ezAWAgr+TkhRmkF/px1gLfY5psc+rU+D2PlCMaOgQwjK7WGaUqyCXWGT8ul8UBaqbrvRJtIDBz/7" +
        "oTr46Q+iHkaY7KBvRTflBKf5tVExP1lV4SPgobO6wH9UhWisDyZWaFgWHqYp6SLMylSlKpRgEVdB" +
        "7qBIeHR+zyEjZKHZblWY05gUFmZ2ohedgIK/87FHPFepTzJQAGRUzG8T021AaEsoUG4rLq0RipIs" +
        "srRzUaoG+xS0WKFV3iActyDSwBKPSxGN07HraFw1VRfr5LXgsk7H+wKS9iOZwhtLMmdRPA1wSnmG" +
        "WIACTmQHVy+5Icyp9WkfBUpI4AOBUh91izsNLE3gg5jiHoqTBaoTxyW7mp1uIRYtmaxUCl1AoX5n" +
        "CpPjPQE3OBag2CB8H0TjMlh5lAAT0frkpsoc/DLvT4OYpnRhVtKU/IAP8HXNJsKst+kITs+dgpkK" +
        "a3bWUQA9gRF/intoItahCij4O6GSkp/8zszb36GyH/u0yix+dJKcnwYwteYs4QJRmAzfI6xFjyJd" +
        "Z4HbCjVV5qdE2te5mqnNAujj1ImoK8AXiW0wxvgH/3PlClOuaXB59bDoMhlYlolFRF4muLR2jDX3" +
        "oflAYdruN1g098BDKrP82WOvHf68rg5ffN7n6KIHfVMFYvO4SZuBUTG/YZXXqFmCGTRghdqmRXmg" +
        "SqzMv4B+O45iuzteStNxLuVELM8vJ7hkV3EUKUahvDb1MlyH15rtVtlvoQ9o8IbCqCsQcxr7GdXR" +
        "muxhsHQ64b6AbjStv3OKIyMBBDQcP5HPVUVQvWlaPCevf6mqxq+9yuUSCK3GpRUoOhX0dTqVkzO4" +
        "iEGVozJ3xFYdnm9M3H7fYYpjWKHS/iMhMIqo03VXYyqBWCGmrym8Fs8Ru9lSWTfnpWaTUokmC1N2" +
        "D++5IcwiwU7gNPQspuHoWMQpvTFN0rXqoOR92oIir/v+RWn9kSyYpvNOliFLO2gsklwi3hvcrE+3" +
        "OY5nV04r3v1e+/fueV+EAwsGU+LzFuEHjJzRBsH65Jhe1wkJ2WKBJgwGEXXy4bMJnklEN7m2qQH2" +
        "66xVj3hWAYUVRXYcvuJvig0+VNv3UhrRxyj9Gl7UFB/IapDWp3lchO1IA7oE4lNEndKeWJPcQURX" +
        "ystgLJQD7EU1xAyZgt1yUlYBtW3ydvOGOnzGXwO4w+dtCkT/73U1fvG3vrYdd/CiLjA8xTmDO2KF" +
        "phSvIrpSXq7ZzJi28D12IDC1Ul4uoctrk5jJouM6TtdPwbideitlxuOxwgrpLD4KCPbMX7h0VLoO" +
        "ioRA6hKHlQjpS9kHHlbqrjfffuG1V9XB099X43/+1fe2vUZerdCkGO378Tv7bKXRY64xWtAUXDi2" +
        "r7rPW61XRys2bEvW8hwR9pebvpVfXndMuNb9E/bXcnyQEmQaX9+qI+bUZ6zoUZrCWYHbLpj+jH0o" +
        "mGZou6YAuhGl77nNFGAXUIPsvZ9Q45vDQKbX0IxOvf5fLuE0YBNQQRBmg8DyQINsOyyrmARBiAOG" +
        "DzRtTbW8IMdAEARXGAIqRRfkGAiC4BIR0DvIMRAEwRWGgM50tW5EjoEgCK6YROHV7ZSF/TiVrwqZ" +
        "Ya47CDM9RRCEFGBOpJ/JhlvILO+7IAgeMQvoLNdRlBqSgiC45khAcUVBWIvz48RGXKowCYKQLKbX" +
        "wteY1pImhT2xPgVB8MoxATUK+hIr/ySdIRYilvQlQRA8caIaExZRmIWmXK7bBAuCIJixLGeX6w62" +
        "sc5eGi1R2Kcy7qMgCIJnbOuBYkmsqErnBwXsS4mr3JcgCLPNUSK9E9jlUddrJ84MsZiwFPgVBIEN" +
        "koCqO90Y1/DPTQvQKNnFJPmGBIsEQeCGLKBmTBWxp6s9m5dDshZotsDcB2XfVI7O+N+yWrYgCAIX" +
        "ngTUD25bUoi/UhCEWKKU+j/zvWK3NKAGDQAAAABJRU5ErkJggg==";

    const string MonogramPng =
        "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" +
        "NNUOLAfSywAAAABJRU5ErkJggg==";
}
