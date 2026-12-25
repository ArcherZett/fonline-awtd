#version 110

#ifdef VERTEX_SHADER
uniform mat4 ProjectionMatrix;

attribute vec2 InPosition;
attribute vec4 InColor;
attribute vec2 InTexCoord;

varying vec4 Color;
varying vec2 TexCoord;

void main( void )
{
    gl_Position = ProjectionMatrix * vec4( InPosition, 0.0, 1.0 );
    Color = InColor;
    TexCoord = InTexCoord;
}
#endif

#ifdef FRAGMENT_SHADER
uniform sampler2D ColorMap;
uniform vec4      ColorMapSize;
uniform float     ColorMapWidth;
uniform float     ColorMapHeight;

uniform vec4  SpriteBorder;
uniform float TimeGame;

varying vec4 Color;
varying vec2 TexCoord;

// безопасная выборка альфы с отступом от краев атласа
float GetSafeAlpha( vec2 uv, vec4 border, vec2 texelSize )
{
    float marginX = texelSize.x * 1.0;
    float marginY = texelSize.y * 1.0;

    if( uv.x < border.x + marginX || uv.x > border.z - marginX ||
        uv.y < border.y + marginY || uv.y > border.w - marginY )
    {
        return 0.0;
    }
    return texture2D( ColorMap, uv ).a;
}

bool CheckPixel( vec2 uv, vec4 border, vec2 texelSize )
{
    return GetSafeAlpha( uv, border, texelSize ) > 0.25;
}

void main( void )
{
    vec4 border = SpriteBorder;
    bool borderSwapped = false;
    vec2 texelSize = vec2( ColorMapSize.z, ColorMapSize.w );

    if( border.w < border.y )
    {
        float tmp = border.y;
        border.y = border.w;
        border.w = tmp;
        borderSwapped = true;
    }

    float stepX = texelSize.x * 1.25;
    float stepY = texelSize.y * 1.25;

    float l = TexCoord.x - stepX;
    float t = TexCoord.y - stepY;
    float r = TexCoord.x + stepX;
    float b = TexCoord.y + stepY;

    bool checkPixelResult = false;

    if( GetSafeAlpha( TexCoord, border, texelSize ) <= 0.25 )
    {
        checkPixelResult = CheckPixel( vec2( l, TexCoord.y ), border, texelSize ) ||
                           CheckPixel( vec2( r, TexCoord.y ), border, texelSize ) ||
                           CheckPixel( vec2( TexCoord.x, t ), border, texelSize ) ||
                           CheckPixel( vec2( TexCoord.x, b ), border, texelSize );
    }

    if( checkPixelResult )
    {
        vec4 outColor = Color;
        outColor.rgb *= 1.20;

        if( outColor.a > 0.1 )
        {
            float borderHeight = border.w - border.y;
            float v = ( borderHeight > 0.0001 ) ? ( TexCoord.y - border.y ) / borderHeight : 0.0;
            float vNorm = clamp( v, 0.0, 1.0 );

            float waveSpeed = 1.0;
            if( vNorm < 0.10 )      waveSpeed = 0.5;
            else if( vNorm < 0.25 ) waveSpeed = 1.0;
            else if( vNorm < 0.40 ) waveSpeed = 1.5;
            else if( vNorm < 0.60 ) waveSpeed = 2.0;
            else                    waveSpeed = 3.0;

            if( !borderSwapped )
                v += 1.0 - mod( TimeGame * waveSpeed, 2.0 );
            else
                v += -1.0 + mod( TimeGame * waveSpeed, 2.0 );

            if( v > 1.0 )
                v = 2.0 - v;
            else if( v < 0.0 )
                v = -v;

            outColor.rgb += ( v * 0.60 - 0.30 ) * 1.20;
            outColor.rgb = clamp( outColor.rgb, 0.0, 1.0 );
        }
        else
        {
            outColor.a = 1.0;
        }

        gl_FragColor = outColor;
    }
    else
    {
        discard;
    }
}
#endif