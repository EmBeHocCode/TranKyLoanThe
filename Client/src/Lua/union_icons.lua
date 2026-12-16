local portraits=require("scripts/hero_portraits")
local icons={}

function icons.bind(modules,env)
    env.itemQualityConst=modules("ItemQualityConst")
    env.itemIconSizeTypeConst=modules("ItemIconSizeTypeConst")
    env.qualityColourConst=modules("QualityColourConst")
    env.resPathConst={Icon="gameImage/icon/",HeadIcon="gameImage/icon/hero/"}
    env.util=setmetatable({addLabelStrokeHex=g.util.addLabelStrokeHex or function(label)
        g.util.addLabelStroke(label,ccc3(0,0,0))
    end},{__index=g.util})
    local base=modules("BaseHeroIcon")
    function env.makeBadge()
        local node=setmetatable({root=Layout:create(),showIconTop=false},{__index=base})
        function node:addChild(child) self.root:addChild(child) end
        function node:setSize(size) self.root:setSize(size) end
        function node:setHtid(id,size)
            local row=env.databaseManager.heroReader:getRowById(id)
            assert(row.name and portraits[row.head_pic] and base.ColorMap[row.init_quality])
            self:setRecord(row,size)
        end
        node:addImage()
        node:addLabelName()
        return node
    end
end

function icons.group(layout,modules,env,dialog,record,back)
    assert(record.condition_name and record.condition_name~="" and #record.condition_ids>0)
    local panel=layout("UI_heroFormation_union_group")
    local list=panel:getUIByName("ListView_hero")
    list:setItemsMargin(10)
    local adapter={}
    function adapter:resetData(ids)
        for i,id in ipairs(ids) do
            local cell=Layout:create()
            cell:setSize(CCSizeMake(105,204))
            local node=env.makeBadge()
            local model=setmetatable({hero_icon=node},{__index=modules("HeroConditionUnionCell")})
            model:setData(id,i)
            node.root:setPosition(ccp(0,40))
            cell:addChild(node.root)
            list:pushBackCustomItem(cell)
        end
    end
    local state=setmetatable({union_id=record.id,label_title=panel:getUIByName("Label_tilte"),
        listView_hero=list,_listViewAdapter=adapter},{__index=modules("HeroConditionUnionPanel")})
    state:refreshPanel()
    local size=dialog.root:getSize()
    panel.root:setAnchorPoint(ccp(0.5,0.5))
    panel.root:setPosition(ccp(size.width/2,size.height/2))
    panel.root:setTouchEnabled(true)
    panel.root:addTouchEventListener(function(_,event) if event==TOUCH_EVENT_ENDED then back() end end)
    return panel
end

return icons
