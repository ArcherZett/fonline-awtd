#version 110

#ifdef VERTEX_SHADER
uniform mat4 ProjectionMatrix;

attribute vec2 InPosition;
attribute vec2 InTexCoord;
attribute vec2 InTexEggCoord;

varying vec2 TexCoord;
varying vec2 TexEggCoord;

void main( void )
{
    gl_Position = ProjectionMatrix * vec4( InPosition, 0.0, 1.0 );
    TexCoord = InTexCoord;
    TexEggCoord = InTexEggCoord;
}
#endif

#ifdef FRAGMENT_SHADER
uniform sampler2D ColorMap;
uniform sampler2D EggMap;

varying vec2 TexCoord;
varying vec2 TexEggCoord;

void main( void )
{
    gl_FragColor = texture2D( ColorMap, TexCoord );

    // Локальные координаты относительно центра круга (20, 20)
    vec2 p = gl_FragCoord.xy - vec2(20.0, 20.0);
    float dist = length(p);

    if (dist <= 20.0)
    {
        // 1. Черный цвет круга
        gl_FragColor.rgb = vec3(0.0);

        // 2. Геометрия буквы 'N' (левая стойка, правая стойка и диагональ)
        bool leftStem  = abs(p.x + 6.0) < 1.2 && abs(p.y) <= 8.0;
        bool rightStem = abs(p.x - 6.0) < 1.2 && abs(p.y) <= 8.0;
        bool diagonal  = abs(p.y + 1.33 * p.x) < 2.2 && abs(p.x) <= 6.0 && abs(p.y) <= 8.0;

        if (leftStem || rightStem || diagonal)
        {
            gl_FragColor.rgb = vec3(0.0, 1.0, 0.0); // Ярко-зеленый цвет
        }
    }

    if( TexEggCoord.x != 0.0 )
        gl_FragColor.a *= texture2D( EggMap, TexEggCoord ).a;
}
#endif